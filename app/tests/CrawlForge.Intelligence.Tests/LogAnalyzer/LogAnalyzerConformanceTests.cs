using System.Text.Json;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Intelligence;
using CrawlForge.Crawler.Canonicalization;
using CrawlForge.Intelligence.LogAnalyzer;
using CrawlForge.Intelligence.Tests.LogAnalyzer.Support;
using Xunit;

namespace CrawlForge.Intelligence.Tests.LogAnalyzer;

/// <summary>
/// Cross-layer conformance for the log-analyzer wire surface (FS-CRAWL-002
/// §11.5–§11.8): the engine records that phase-05 maps to REST/MCP and the
/// frontend consumes must keep their locked member names, enum values and
/// vocabulary tokens. The last test runs the real persistence stack end to end
/// (import → correlation → paged read model) so the shape is proven on
/// produced values, not hand-built ones.
/// </summary>
public sealed class LogAnalyzerConformanceTests
{
    private static readonly JsonSerializerOptions Wire = new(JsonSerializerDefaults.Web);

    private static string[] JsonMembers<T>(T value) =>
        JsonSerializer.SerializeToElement(value, Wire).EnumerateObject().Select(p => p.Name).ToArray();

    [Fact]
    public void ImportRequest_WireMembersAndDefaultsAreLocked()
    {
        var request = new LogImportRequest(1, @"C:\logs\access.log", "https://example.com");

        Assert.Equal(
            ["ProjectId", "SourceFilePath", "BaseUri", "Format", "WindowStart", "WindowEnd", "VerificationMode", "ProjectHosts"],
            typeof(LogImportRequest).GetProperties().Select(p => p.Name).ToArray());
        Assert.Equal(
            ["projectId", "sourceFilePath", "baseUri", "format", "windowStart", "windowEnd", "verificationMode", "projectHosts"],
            JsonMembers(request));
        Assert.Null(request.Format);
        Assert.Null(request.WindowStart);
        Assert.Null(request.WindowEnd);
        Assert.Null(request.ProjectHosts);
        Assert.Equal(BotVerificationMode.CidrOnly, request.VerificationMode);
    }

    [Fact]
    public void ImportOutcome_WireMembersAreLocked()
    {
        var outcome = new LogImportOutcome(7, LogImportStatus.Completed, EmptyCounters(), null);

        Assert.Equal(["importId", "status", "counters", "error"], JsonMembers(outcome));
    }

    [Fact]
    public void CountersPayload_WireMembersAreLocked()
    {
        Assert.Equal(
            [
                "linesParsed", "linesAccepted", "linesRejected", "linesOutOfWindow", "errorSamples",
                "firstSeen", "lastSeen", "bytesServed", "queryVariantTotal", "uniqueUrls", "botIpSamples",
                "catalogueVersion", "catalogueRevision"
            ],
            JsonMembers(EmptyCounters()));
    }

    [Fact]
    public void CorrelationRowAndPage_WireMembersAreLocked()
    {
        var row = new LogCorrelationRow("https://example.com/orphan", 3, 3, "Googlebot Desktop", false, "{}");
        var page = new LogCorrelationPage(LogCorrelationView.Orphans, [row], 1, []);

        Assert.Equal(["canonicalUrl", "hitCount", "searchBotHits", "botFamily", "inCrawl", "evidenceJson"], JsonMembers(row));
        Assert.Equal(["view", "rows", "totalCount", "outOfScopeOrphans"], JsonMembers(page));
    }

    [Fact]
    public void CorrelationViewNumericValues_AreFrozenForTheRestEnum()
    {
        Assert.Equal(0, (int)LogCorrelationView.Summary);
        Assert.Equal(1, (int)LogCorrelationView.Orphans);
        Assert.Equal(2, (int)LogCorrelationView.Waste);
        Assert.Equal(3, (int)LogCorrelationView.Uncrawled);
        Assert.Equal(
            ["Summary", "Orphans", "Waste", "Uncrawled"],
            Enum.GetNames<LogCorrelationView>());
    }

    [Fact]
    public void RuleKeysAndHubEventNames_MatchTheFrozenVocabulary()
    {
        Assert.Equal("logs.true-orphan", LogRuleKeys.TrueOrphan);
        Assert.Equal("logs.crawl-budget-waste", LogRuleKeys.CrawlBudgetWaste);
        Assert.Equal("logs.uncrawled-indexable", LogRuleKeys.UncrawledIndexable);
        Assert.Equal("log-import-progress", LogHubEventNames.LogImportProgress);
        Assert.Equal("log-import-completed", LogHubEventNames.LogImportCompleted);
        Assert.Equal(AuditCategory.LogIntelligence, Enum.Parse<AuditCategory>("LogIntelligence"));
    }

    [Fact]
    public async Task CorrelationReadModel_ProducesTheLockedPageShapeOnTheRealStack()
    {
        await using var database = await LogAnalyzerTestDatabase.CreateAsync();
        await database.SeedProjectAndAuditAsync(1, 1);
        await database.InsertUrlAsync(1, "https://example.com/page-a", depth: 1);
        var catalogue = BotCatalogue.Load(TestAssets.BotCataloguePath());
        var service = new LogImportService(
            database.Provider,
            new LogFileParser(),
            new BotVerifier(catalogue),
            new UrlCanonicalizer(),
            new RecordingHub(),
            catalogue);
        var logPath = database.WriteLogFile("access.log", LogSamples.CombinedSample());
        var outcome = await service.ImportAsync(new LogImportRequest(1, logPath, "https://example.com"));
        Assert.Equal(LogImportStatus.Completed, outcome.Status);

        var engine = new LogCorrelationEngine(database.Provider);
        var imported = await service.ListImportsAsync(1);
        Assert.Single(imported);

        var page = await engine.GetCorrelationPageAsync(1, outcome.ImportId, LogCorrelationView.Orphans, 0, 10);

        Assert.Equal(LogCorrelationView.Orphans, page.View);
        Assert.NotNull(page.Rows);
        Assert.NotNull(page.OutOfScopeOrphans);
        Assert.True(page.TotalCount >= page.Rows.Count);
        Assert.All(page.Rows, row =>
        {
            Assert.False(string.IsNullOrWhiteSpace(row.CanonicalUrl));
            Assert.False(row.InCrawl);
            using var evidence = JsonDocument.Parse(row.EvidenceJson);
            Assert.True(evidence.RootElement.TryGetProperty("hitCount", out _));
            Assert.True(evidence.RootElement.TryGetProperty("searchBotHits", out _));
            Assert.True(evidence.RootElement.TryGetProperty("families", out _));
        });
    }

    private static LogImportCountersPayload EmptyCounters() =>
        new(0, 0, 0, 0, [], null, null, 0, 0, 0, [], null, null);
}
