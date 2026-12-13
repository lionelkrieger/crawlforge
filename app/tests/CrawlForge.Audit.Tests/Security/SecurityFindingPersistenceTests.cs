using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Security;
using CrawlForge.Audit.Tests.Security.Support;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using Xunit;

namespace CrawlForge.Audit.Tests.Security;

/// <summary>
/// Unit tests for the security finding-draft → persistence mapping: the locked
/// <see cref="FindingDto"/> shape, the first-seen audit reference (§7.5) and the
/// shared project-scoped suppression rule.
/// </summary>
public sealed class SecurityFindingPersistenceTests
{
    private static FindingDraft Draft(
        string ruleKey = "security.https",
        FindingSeverity severity = FindingSeverity.Warning,
        long? urlId = null) =>
        new(ruleKey, AuditCategory.SecurityAndProtocol, severity, urlId, """{"check":"https-usage"}""", "rec." + ruleKey);

    /// <summary>Creates a real URL row so the findings-table FK is satisfied.</summary>
    private static async Task<long> CreateUrlAsync(SecuritySqliteStack stack, long auditId)
    {
        var url = await stack.CreateUrlAsync(auditId, "/page");
        return url.Id;
    }

    [Fact]
    public void ToFindingDto_MapsTheLockedShape()
    {
        var draft = Draft();
        var dto = SecurityFindingPersistence.ToFindingDto(draft, auditId: 42);

        Assert.Equal(0, dto.Id);
        Assert.Equal(42, dto.AuditId);
        Assert.Equal(draft.RuleKey, dto.RuleKey);
        Assert.Equal(draft.Category, dto.Category);
        Assert.Equal(draft.Severity, dto.Severity);
        Assert.Equal(draft.UrlId, dto.UrlId);
        Assert.Equal(draft.EvidenceJson, dto.EvidenceJson);
        Assert.Equal(draft.RecommendationKey, dto.RecommendationKey);
        Assert.False(dto.IsSuppressed);
    }

    [Fact]
    public async Task EmitAsync_PersistsInOrder_WithFirstSeenAuditReference()
    {
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, projectId, _) = await stack.CreateAuditAsync();
        var urlId = await CreateUrlAsync(stack, auditId);

        var drafts = new[] { Draft(urlId: urlId), Draft(SecurityRuleKeys.SecurityHeaders, urlId: urlId), Draft(SecurityRuleKeys.MixedContent, FindingSeverity.Error, urlId) };
        var persisted = await new SecurityFindingPersistence(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, drafts);

        Assert.Equal(3, persisted.Count);
        Assert.Equal(
        [
            SecurityRuleKeys.HttpsUsage,
            SecurityRuleKeys.SecurityHeaders,
            SecurityRuleKeys.MixedContent,
        ],
        persisted.Select(finding => finding.RuleKey));
        Assert.All(persisted, finding => Assert.Equal(auditId, finding.AuditId));
        Assert.All(persisted, finding => Assert.False(finding.IsSuppressed));

        var first = Assert.Single(persisted, finding => finding.RuleKey == SecurityRuleKeys.HttpsUsage);
        using var evidence = JsonDocument.Parse(first.EvidenceJson);
        Assert.Equal("https-usage", evidence.RootElement.GetProperty("check").GetString());
        Assert.Equal(auditId, evidence.RootElement.GetProperty("firstSeenAuditId").GetInt64());
    }

    [Fact]
    public async Task EmitAsync_AppliesProjectScopedSuppression()
    {
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, projectId, _) = await stack.CreateAuditAsync();
        var urlId = await CreateUrlAsync(stack, auditId);
        await stack.Suppressions.CreateAsync(new FindingSuppressionDto(
            Id: 0,
            ProjectId: projectId,
            SuppressionKey: "suppress-headers",
            RuleKey: SecurityRuleKeys.SecurityHeaders,
            UrlId: null,
            FindingScope: null,
            IsSuppressed: true,
            CreatedAt: DateTimeOffset.UtcNow));

        var drafts = new[] { Draft(urlId: urlId), Draft(SecurityRuleKeys.SecurityHeaders, urlId: urlId) };
        var persisted = await new SecurityFindingPersistence(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, drafts);

        Assert.False(Assert.Single(persisted, finding => finding.RuleKey == SecurityRuleKeys.HttpsUsage).IsSuppressed);
        Assert.True(Assert.Single(persisted, finding => finding.RuleKey == SecurityRuleKeys.SecurityHeaders).IsSuppressed);
    }

    [Fact]
    public async Task EmitAsync_ABlankSuppressionSuppressesNothing()
    {
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, projectId, _) = await stack.CreateAuditAsync();
        var urlId = await CreateUrlAsync(stack, auditId);
        await stack.Suppressions.CreateAsync(new FindingSuppressionDto(
            Id: 0,
            ProjectId: projectId,
            SuppressionKey: "blank",
            RuleKey: null,
            UrlId: null,
            FindingScope: null,
            IsSuppressed: true,
            CreatedAt: DateTimeOffset.UtcNow));

        var persisted = await new SecurityFindingPersistence(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, [Draft(urlId: urlId)]);
        Assert.False(Assert.Single(persisted).IsSuppressed);
    }

    [Fact]
    public async Task EmitAsync_MatchesTheSharedEmitterForSecurityDrafts()
    {
        // The family-owned mapper and the shared FindingEmitter must agree on the
        // security wire (suppression + first-seen enrichment); otherwise the
        // wiring workpiece would have to choose between two behaviours.
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, projectId, _) = await stack.CreateAuditAsync();
        var urlId = await CreateUrlAsync(stack, auditId);
        var drafts = new[] { Draft(urlId: urlId), Draft(SecurityRuleKeys.MixedContent, FindingSeverity.Error, urlId) };

        var family = await new SecurityFindingPersistence(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, drafts);
        var shared = await new FindingEmitter(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, drafts);

        Assert.Equal(family.Select(finding => finding.RuleKey), shared.Select(finding => finding.RuleKey));
        Assert.Equal(family.Select(finding => finding.IsSuppressed), shared.Select(finding => finding.IsSuppressed));
        foreach (var (familyFinding, sharedFinding) in family.Zip(shared))
        {
            using var familyEvidence = JsonDocument.Parse(familyFinding.EvidenceJson);
            using var sharedEvidence = JsonDocument.Parse(sharedFinding.EvidenceJson);
            Assert.Equal(
                familyEvidence.RootElement.GetProperty("firstSeenAuditId").GetInt64(),
                sharedEvidence.RootElement.GetProperty("firstSeenAuditId").GetInt64());
        }
    }

    [Fact]
    public async Task EmitAsync_IsScopedToTheProject()
    {
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, projectId, _) = await stack.CreateAuditAsync();
        var urlId = await CreateUrlAsync(stack, auditId);
        var otherProject = await stack.Projects.CreateAsync(new ProjectDto(
            Id: 0,
            Name: "other",
            Description: null,
            TagsJson: null,
            CreatedAt: DateTimeOffset.UtcNow,
            UpdatedAt: DateTimeOffset.UtcNow,
            ScopeSummary: null,
            IsDeleted: false));
        await stack.Suppressions.CreateAsync(new FindingSuppressionDto(
            Id: 0,
            ProjectId: otherProject.Id,
            SuppressionKey: "other-project",
            RuleKey: SecurityRuleKeys.HttpsUsage,
            UrlId: null,
            FindingScope: null,
            IsSuppressed: true,
            CreatedAt: DateTimeOffset.UtcNow));

        var persisted = await new SecurityFindingPersistence(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, [Draft(urlId: urlId)]);
        Assert.False(Assert.Single(persisted).IsSuppressed);
    }
}
