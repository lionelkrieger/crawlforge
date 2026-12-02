using System.Text.Json;
using CrawlForge.Tools.Governance;
using Xunit;

namespace CrawlForge.Tests.Governance;

/// <summary>
/// Opt-in WIRE-xx fixture proofs plus the live baseline ratchet. The WIRE rules
/// are absent from the default report; only these tests (and --wiring) enable them.
/// The live ratchet / allowlist / inventory-staleness tests carry Category=WiringGate
/// and are excluded from the default `dotnet test` (D-025); the orchestrator runs them
/// at wave gates with --filter "Category=WiringGate".
/// </summary>
public sealed class WiringTests
{
    private static readonly string BaselinePath = Path.Combine(TestPaths.ProjectDirectory, "wiring-baseline.json");
    private static readonly string InventoryPath = Path.Combine(TestPaths.AppRoot, "CODEMAP.generated.md");

    [Theory]
    [InlineData("WIRE-01")]
    [InlineData("WIRE-02")]
    [InlineData("WIRE-03")]
    [InlineData("WIRE-04")]
    [InlineData("WIRE-05")]
    [InlineData("WIRE-06")]
    public void Rule_fires_on_planted_violation_and_is_quiet_on_clean_fixture(string ruleId)
    {
        var engine = new GovernanceAnalyzerEngine();
        var violationRoot = Path.Combine(TestPaths.FixturesRoot, ruleId, "violation");
        var cleanRoot = Path.Combine(TestPaths.FixturesRoot, ruleId, "clean");

        var violation = engine.Analyze(new GovernanceAnalysisRequest(
            violationRoot, RuleFilter: [ruleId], WiringEnabled: true));
        var clean = engine.Analyze(new GovernanceAnalysisRequest(
            cleanRoot, RuleFilter: [ruleId], WiringEnabled: true));

        Assert.Contains(violation.Violations, v => v.RuleId == ruleId
            && v.File.Replace('\\', '/').StartsWith("src/", StringComparison.Ordinal));
        Assert.DoesNotContain(clean.Violations, v => v.RuleId == ruleId);
    }

    [Fact]
    public void Wire_catalog_is_opt_in_and_every_rule_declares_its_detection_basis()
    {
        Assert.Equal(6, WiringRuleCatalog.All.Count);
        Assert.All(WiringRuleCatalog.All, rule =>
        {
            Assert.StartsWith("WIRE-", rule.Id);
            Assert.False(string.IsNullOrWhiteSpace(rule.DetectionBasis));
            Assert.Contains("LIMITS", rule.DetectionBasis);
        });

        var defaultReport = new GovernanceAnalyzerEngine().Analyze(new GovernanceAnalysisRequest(TestPaths.SrcRoot));
        Assert.Equal(20, defaultReport.Rules.Count);
        Assert.DoesNotContain(defaultReport.Rules, rule => WiringRuleCatalog.IsWire(rule.Id));
        Assert.DoesNotContain(defaultReport.Violations, violation => WiringRuleCatalog.IsWire(violation.RuleId));
    }

    [Fact]
    [Trait("Category", "WiringGate")]
    public void Live_wiring_findings_are_all_accepted_by_the_baseline()
    {
        var accepted = LoadBaselineKeys();
        var unexpected = LiveFindings().Where(v => !accepted.Contains(WiringRules.Key(v))).ToList();

        Assert.True(unexpected.Count == 0, UnexpectedMessage(unexpected, accepted));
    }

    [Fact]
    [Trait("Category", "WiringGate")]
    public void Baseline_entry_that_no_longer_occurs_names_the_entry_to_delete()
    {
        var current = LiveFindings().Select(WiringRules.Key).ToHashSet(StringComparer.Ordinal);
        var (keys, reasons) = LoadBaselineEntries();
        var stale = keys.Where(key => !current.Contains(key)).OrderBy(k => k, StringComparer.Ordinal).ToList();

        Assert.True(stale.Count == 0,
            "Baseline entries no longer occur (the gaps were fixed); delete these entries from "
            + "app/tests/governance/wiring-baseline.json:\n  "
            + string.Join("\n  ", stale.Select(key => key + " — " + reasons[key])));
    }

    [Fact]
    [Trait("Category", "WiringGate")]
    public void Wiring_baseline_allowlist_tracks_backend_only_routes()
    {
        var routes = LiveFindings()
            .Where(v => v.Evidence.StartsWith("backend-without-frontend:", StringComparison.Ordinal))
            .Select(v => v.Evidence["backend-without-frontend:".Length..])
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);
        var allowlist = LoadAllowlist();

        var missing = routes.Where(route => !allowlist.ContainsKey(route)).OrderBy(r => r, StringComparer.Ordinal).ToList();
        Assert.True(missing.Count == 0,
            "Backend-only REST routes have no explicit WIRE-03 allowlist entry:\n  " + string.Join("\n  ", missing));

        var stale = allowlist.Keys.Where(route => !routes.Contains(route)).OrderBy(r => r, StringComparer.Ordinal).ToList();
        Assert.True(stale.Count == 0,
            "WIRE-03 allowlist entries no longer occur; delete them from wiring-baseline.json:\n  "
            + string.Join("\n  ", stale));
    }

    [Fact]
    [Trait("Category", "WiringGate")]
    public void Generated_inventory_is_up_to_date()
    {
        var generated = WiringInventory.GenerateInventory(TestPaths.SrcRoot);
        var checkedIn = File.ReadAllText(InventoryPath);

        Assert.True(string.Equals(checkedIn, generated, StringComparison.Ordinal),
            "app/CODEMAP.generated.md is out of date. Regenerate it with:\n"
            + "  dotnet run --project tools/governance-analyzer -- --root <app>\\src "
            + "--inventory <app>\\CODEMAP.generated.md");
    }

    [Fact]
    public void Dummy_registered_service_in_scratch_copy_fails_the_ratchet_with_a_clear_message()
    {
        var scratch = TestPaths.CreateScratchDirectory();
        try
        {
            var module = Path.Combine(scratch, "src", "backend", "CrawlForge.Host", "Composition", "ScratchModule.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(module)!);
            File.WriteAllText(module, """
                using Microsoft.Extensions.DependencyInjection;
                namespace Scratch.Composition;
                public interface IScratchDummyService;
                public interface IHostModule { void ConfigureServices(IServiceCollection services); }
                public sealed class ScratchModule : IHostModule
                {
                    public void ConfigureServices(IServiceCollection services) =>
                        services.AddSingleton<IScratchDummyService>(_ => new ScratchDummyService());
                }
                public sealed class ScratchDummyService : IScratchDummyService;
                """);

            var findings = new GovernanceAnalyzerEngine().Analyze(new GovernanceAnalysisRequest(
                scratch, WiringEnabled: true, RuleFilter: [WiringRuleCatalog.Wire01]))
                .Violations.Where(v => v.RuleId == WiringRuleCatalog.Wire01).ToList();

            var message = UnexpectedMessage(findings, new HashSet<string>());
            Assert.Contains("NEW unwired code", message, StringComparison.Ordinal);
            Assert.Contains("service:IScratchDummyService", message, StringComparison.Ordinal);
            Assert.Contains("ScratchModule.cs", message, StringComparison.Ordinal);
        }
        finally
        {
            if (Directory.Exists(scratch))
            {
                Directory.Delete(scratch, recursive: true);
            }
        }
    }

    private static List<GovernanceViolation> LiveFindings() =>
        new GovernanceAnalyzerEngine()
            .Analyze(new GovernanceAnalysisRequest(TestPaths.SrcRoot, WiringEnabled: true))
            .Violations
            .Where(v => WiringRuleCatalog.IsWire(v.RuleId))
            .ToList();

    private static HashSet<string> LoadBaselineKeys() => LoadBaselineEntries().Keys;

    private static (HashSet<string> Keys, Dictionary<string, string> Reasons) LoadBaselineEntries()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(BaselinePath));
        var keys = new HashSet<string>(StringComparer.Ordinal);
        var reasons = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in document.RootElement.GetProperty("accepted").EnumerateArray())
        {
            var ruleId = entry.GetProperty("ruleId").GetString();
            var key = entry.GetProperty("key").GetString()!;
            Assert.StartsWith(ruleId + "|", key, StringComparison.Ordinal);
            keys.Add(key);
            reasons[key] = entry.TryGetProperty("reason", out var reason)
                ? reason.GetString() ?? string.Empty
                : string.Empty;
        }

        return (keys, reasons);
    }

    private static Dictionary<string, string> LoadAllowlist()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(BaselinePath));
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in document.RootElement.GetProperty("allowlist")
                     .GetProperty(WiringRuleCatalog.Wire03).EnumerateArray())
        {
            result[entry.GetProperty("path").GetString()!] = entry.GetProperty("reason").GetString() ?? string.Empty;
        }

        return result;
    }

    private static string UnexpectedMessage(
        IEnumerable<GovernanceViolation> findings, IReadOnlySet<string> accepted)
    {
        var unexpected = findings.Where(v => !accepted.Contains(WiringRules.Key(v)))
            .OrderBy(v => v, Comparer<GovernanceViolation>.Create(GovernanceViolation.Compare))
            .ToList();
        return "NEW unwired code (WIRE finding not accepted in app/tests/governance/wiring-baseline.json):\n"
            + string.Join("\n", unexpected.Select(v =>
                $"  {WiringRules.Key(v)} — {v.File}:{v.Line} — {v.Message}"));
    }
}
