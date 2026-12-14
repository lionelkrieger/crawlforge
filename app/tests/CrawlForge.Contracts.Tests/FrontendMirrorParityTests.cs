using System.Reflection;
using System.Text.RegularExpressions;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Enums;
using Xunit;

namespace CrawlForge.Contracts.Tests;

/// <summary>
/// Frontend mirror parity (WP-10-A1, D-021): the frozen catalogs in
/// app/src/frontend/src/contracts/api/vocabulary.ts must match the locked
/// backend assembly byte for byte — every AuditCategory / WafChallengeClass /
/// CaptureMode / PatternCaptureMode / CaptureSource / DiscoverySource wire
/// value, every IndexabilityFlags bit and every FindingRuleKeys constant.
/// Real producer (the contracts assembly) → real consumer (the frontend
/// mirror the UI code imports); extending one side without the other fails
/// here before the phase gate.
/// </summary>
public class FrontendMirrorParityTests
{
    private static string RepoRoot { get; } = FindRepoRoot();

    private static string ContractsDir =>
        Path.Combine(RepoRoot, "app", "src", "frontend", "src", "contracts", "api");

    private static string VocabularyTs => Path.Combine(ContractsDir, "vocabulary.ts");

    private static string ProjectsTs => Path.Combine(ContractsDir, "projects.ts");

    private static string AuditsTs => Path.Combine(ContractsDir, "audits.ts");

    [Fact]
    public void AuditCategoryMirrorMatchesTheBackendVocabulary()
    {
        string source = File.ReadAllText(VocabularyTs);
        string[] members = ExtractConstArray(source, "AUDIT_CATEGORY_MEMBERS");
        string[] wire = ExtractConstArray(source, "AUDIT_CATEGORY_WIRE_VALUES");

        Assert.Equal(Enum.GetNames<AuditCategory>(), members);
        Assert.Equal(Enum.GetValues<AuditCategory>().Select(EnumWireNames.ToWireValue), wire);

        // The §7.4 display labels of the three new categories are locked.
        Assert.Contains("images: 'Images'", source, StringComparison.Ordinal);
        Assert.Contains("securityandprotocol: 'Security & protocol'", source, StringComparison.Ordinal);
        Assert.Contains("internationalization: 'Internationalization'", source, StringComparison.Ordinal);
    }

    [Fact]
    public void WafChallengeClassMirrorMatchesTheBackendVocabulary()
    {
        string[] wire = ExtractConstArray(File.ReadAllText(VocabularyTs), "WAF_CHALLENGE_CLASS_WIRE_VALUES");
        Assert.Equal(Enum.GetValues<WafChallengeClass>().Select(EnumWireNames.ToWireValue), wire);
    }

    [Fact]
    public void CaptureModeMirrorMatchesTheBackendVocabulary()
    {
        string[] wire = ExtractConstArray(File.ReadAllText(VocabularyTs), "CAPTURE_MODE_WIRE_VALUES");
        Assert.Equal(Enum.GetValues<CaptureMode>().Select(EnumWireNames.ToWireValue), wire);
    }

    [Fact]
    public void PatternCaptureMirrorMatchesTheBackendVocabulary()
    {
        string[] wire = ExtractConstArray(File.ReadAllText(VocabularyTs), "PATTERN_CAPTURE_WIRE_VALUES");
        Assert.Equal(Enum.GetValues<PatternCaptureMode>().Select(EnumWireNames.ToWireValue), wire);
    }

    [Fact]
    public void CaptureSourceMirrorMatchesTheBackendVocabulary()
    {
        string[] wire = ExtractConstArray(File.ReadAllText(VocabularyTs), "CAPTURE_SOURCE_WIRE_VALUES");
        Assert.Equal(Enum.GetValues<CaptureSource>().Select(EnumWireNames.ToWireValue), wire);
    }

    [Fact]
    public void DiscoverySourceMirrorMatchesTheBackendVocabulary()
    {
        string[] wire = ExtractConstArray(File.ReadAllText(VocabularyTs), "DISCOVERY_SOURCE_WIRE_VALUES");
        Assert.Equal(Enum.GetValues<DiscoverySource>().Select(EnumWireNames.ToWireValue), wire);
        // WP-11-A1 (D-028 R1): discovered-by-click joins the frozen mirror.
        Assert.Contains("click", wire);
    }

    [Fact]
    public void ContentArtifactKindMirrorMatchesTheBackendVocabulary()
    {
        string[] wire = ExtractConstArray(File.ReadAllText(VocabularyTs), "CONTENT_ARTIFACT_KIND_WIRE_VALUES");
        Assert.Equal(Enum.GetValues<ContentArtifactKind>().Select(EnumWireNames.ToWireValue), wire);
        // WP-11-A1 (D-028 R3): the navigation-inventory kind joins the frozen mirror.
        Assert.Contains("navigationinventory", wire);
        // WP-12-A1 (D-041/CR-032): the fetched robots.txt body joins it too.
        Assert.Contains("robotstxt", wire);
    }

    [Fact]
    public void GovernanceVerdictMirrorMatchesTheBackendVocabulary()
    {
        // WP-12-A1 (D-041/CR-032): the governance verdict catalog mirrors the
        // locked backend vocabulary; unreachable is the additive member.
        string[] wire = ExtractConstArray(File.ReadAllText(VocabularyTs), "GOVERNANCE_VERDICT_WIRE_VALUES");
        Assert.Equal(Enum.GetValues<GovernanceVerdict>().Select(EnumWireNames.ToWireValue), wire);
        Assert.Contains("unreachable", wire);
    }

    [Fact]
    public void RobotsUnreachablePolicyMirrorMatchesTheBackendVocabulary()
    {
        // WP-12-A1 (D-041/CR-032): the §4.4.1 policy tokens of the behavior
        // document member robotsPolicy.
        string[] wire = ExtractConstArray(File.ReadAllText(VocabularyTs), "ROBOTS_UNREACHABLE_POLICY_WIRE_VALUES");
        Assert.Equal(Enum.GetValues<RobotsUnreachablePolicy>().Select(EnumWireNames.ToWireValue), wire);
        Assert.Equal(["crawl-and-flag", "skip-host"], wire);
    }

    [Fact]
    public void IndexabilityFlagBitsMirrorMatchesTheBackendFlags()
    {
        string source = File.ReadAllText(VocabularyTs);
        int start = source.IndexOf("export const INDEXABILITY_FLAG_BITS = {", StringComparison.Ordinal);
        Assert.True(start >= 0, "INDEXABILITY_FLAG_BITS catalog is missing from vocabulary.ts.");
        int end = source.IndexOf("} as const;", start, StringComparison.Ordinal);
        Assert.True(end > start, "INDEXABILITY_FLAG_BITS catalog is not frozen with 'as const'.");
        string block = source[start..end];

        Dictionary<string, int> mirrored = Regex.Matches(block, @"(\w+):\s*(\d+)")
            .ToDictionary(m => m.Groups[1].Value, m => int.Parse(m.Groups[2].Value), StringComparer.Ordinal);

        Dictionary<string, int> expected = Enum.GetValues<IndexabilityFlags>()
            .ToDictionary(f => char.ToLowerInvariant(f.ToString()[0]) + f.ToString()[1..], f => (int)f, StringComparer.Ordinal);

        Assert.Equal(expected, mirrored);
        Assert.Equal(16, mirrored["canonicalElsewhere"]);
    }

    [Fact]
    public void FindingRuleKeysMirrorMatchesTheLockedCatalog()
    {
        string source = File.ReadAllText(VocabularyTs);
        int start = source.IndexOf("export const FINDING_RULE_KEYS = {", StringComparison.Ordinal);
        Assert.True(start >= 0, "FINDING_RULE_KEYS catalog is missing from vocabulary.ts.");
        int end = source.IndexOf("} as const;", start, StringComparison.Ordinal);
        Assert.True(end > start, "FINDING_RULE_KEYS catalog is not frozen with 'as const'.");
        string block = source[start..end];

        Dictionary<string, string> mirrored = Regex.Matches(block, @"(\w+):\s*'([^']*)'")
            .ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value, StringComparer.Ordinal);

        Dictionary<string, string> expected = typeof(FindingRuleKeys)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .ToDictionary(f => f.Name, f => (string)f.GetRawConstantValue()!, StringComparer.Ordinal);

        Assert.Equal(expected, mirrored);
    }

    [Fact]
    public void ConfigurationWireShapesCarryTheAdditiveCaptureFields()
    {
        string projects = File.ReadAllText(ProjectsTs);
        Assert.Contains("readonly captureMode?: CaptureModeWire | null;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly captureSettings?: CaptureSettings | null;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly redirectChecks?: RedirectCheckSettings | null;", projects, StringComparison.Ordinal);

        // Read, create and update shapes all accept the additive fields.
        Assert.Contains("export interface AuditConfiguration extends ConfigurationSummary, ExtensionSettings, CaptureConfigurationFields, SiteTypeConfigurationFields", projects, StringComparison.Ordinal);
        Assert.Contains("export interface ConfigurationCreateRequest extends ExtensionSettings, CaptureConfigurationFields, SiteTypeConfigurationFields", projects, StringComparison.Ordinal);
        Assert.Contains("export interface ConfigurationUpdateRequest extends ExtensionSettings, CaptureConfigurationFields, SiteTypeConfigurationFields", projects, StringComparison.Ordinal);

        // The settings document mirrors every §5.6.1/§5.6.2 knob.
        Assert.Contains("readonly adaptiveSampleSizePerGroup?: number;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly materialChangeWordCountThreshold?: number;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly dualStorageWarningThresholdBytes?: number;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly renderWaitQuietMs?: number;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly renderWaitHardCapMs?: number;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly renderingPoolSize?: number | null;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly patternOverrides?: readonly CapturePatternOverride[] | null;", projects, StringComparison.Ordinal);

        // The four CR-029 toggles.
        Assert.Contains("readonly crossHost?: boolean;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly temporaryStatus?: boolean;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly nonIndexableTarget?: boolean;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly httpsDowngrade?: boolean;", projects, StringComparison.Ordinal);
    }

    [Fact]
    public void ConfigurationWireShapesCarryTheAdditiveSiteTypeFields()
    {
        // WP-11-A1 (D-028 R4): hash-route mode + click-discovery carriers mirror
        // the additive AuditConfigurationWire/ConfigurationCreateRequest/
        // ConfigurationUpdateRequest members on the shared site-type base.
        string projects = File.ReadAllText(ProjectsTs);
        Assert.Contains("readonly hashRouteMode?: boolean | null;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly clickDiscovery?: ClickDiscoverySettings | null;", projects, StringComparison.Ordinal);
        Assert.Contains("export interface SiteTypeConfigurationFields {", projects, StringComparison.Ordinal);

        // The click-discovery document mirrors every §5.6.4 knob.
        Assert.Contains("export interface ClickDiscoverySettings {", projects, StringComparison.Ordinal);
        Assert.Contains("readonly enabled?: boolean | null;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly perPageClickBudget?: number | null;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly safetyExclusions?: readonly string[] | null;", projects, StringComparison.Ordinal);
    }

    [Fact]
    public void WireShapesCarryTheAdditiveRobotsResilienceAndCrawlInputFields()
    {
        // WP-12-A1 (D-041/CR-032): robotsPolicy + sitemapSeeds on the shared
        // configuration shapes, listBounded on audit start, the
        // runWithoutRobotsRules marker on audit detail, and the unreachable
        // governance detail on the bot-governance row. All additive members.
        string projects = File.ReadAllText(ProjectsTs);
        Assert.Contains("readonly robotsPolicy?: RobotsUnreachablePolicyWire | null;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly sitemapSeeds?: readonly string[] | null;", projects, StringComparison.Ordinal);
        Assert.Contains("export interface RobotsResilienceConfigurationFields {", projects, StringComparison.Ordinal);
        Assert.Contains("SiteTypeConfigurationFields, RobotsResilienceConfigurationFields {", projects, StringComparison.Ordinal);

        string audits = File.ReadAllText(AuditsTs);
        Assert.Contains("readonly listBounded?: boolean;", audits, StringComparison.Ordinal);
        Assert.Contains("readonly runWithoutRobotsRules?: boolean | null;", audits, StringComparison.Ordinal);

        string geo = File.ReadAllText(Path.Combine(ContractsDir, "geo.ts"));
        Assert.Contains("readonly verdict?: GovernanceVerdictWire | null;", geo, StringComparison.Ordinal);
        Assert.Contains("readonly statusCode?: number | null;", geo, StringComparison.Ordinal);
        Assert.Contains("readonly error?: string | null;", geo, StringComparison.Ordinal);
        Assert.Contains("readonly observedAt?: IsoTimestamp | null;", geo, StringComparison.Ordinal);
    }

    [Fact]
    public void ConsentSettingsWireShapeCarriesTheAdditiveBeaconPatterns()    {
        // WP-10-A3 (D-027): the consent settings mirror gains the optional
        // beaconPatterns content member and the BeaconPattern interface; the two
        // existing bools are unchanged.
        string projects = File.ReadAllText(ProjectsTs);
        Assert.Contains("export interface BeaconPattern", projects, StringComparison.Ordinal);
        Assert.Contains("readonly name: string;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly pattern: string;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly target: string;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly consentModeV2Enabled: boolean;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly beaconDetectionEnabled: boolean;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly beaconPatterns?: readonly BeaconPattern[] | null;", projects, StringComparison.Ordinal);
    }

    [Fact]
    public void ConsentStateMirrorMatchesTheBackendVocabulary()
    {
        // WP-11-A2 (D-029): the consent-state tokens mirror the locked backend set.
        string[] wire = ExtractConstArray(File.ReadAllText(VocabularyTs), "CONSENT_STATE_WIRE_VALUES");
        Assert.Equal(ConsentStateTokens.All, wire);
    }

    [Fact]
    public void ConsentSettingsWireShapeCarriesTheAdditiveConsentStates()
    {
        // WP-11-A2 (D-029): the consent settings mirror gains the optional
        // consentStates member plus the ConsentStates/ConsentPlatformSelector
        // interfaces; the beaconPatterns member is untouched.
        string projects = File.ReadAllText(ProjectsTs);
        Assert.Contains("readonly consentStates?: ConsentStates | null;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly beaconPatterns?: readonly BeaconPattern[] | null;", projects, StringComparison.Ordinal);
        Assert.Contains("export interface ConsentStates {", projects, StringComparison.Ordinal);
        Assert.Contains("readonly states: readonly ConsentStateWire[];", projects, StringComparison.Ordinal);
        Assert.Contains("readonly platformSelectors?: readonly ConsentPlatformSelector[] | null;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly sampleSize?: number | null;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly sampleEveryUrl?: boolean | null;", projects, StringComparison.Ordinal);
        Assert.Contains("export interface ConsentPlatformSelector {", projects, StringComparison.Ordinal);
        Assert.Contains("readonly platform: string;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly acceptSelector?: string | null;", projects, StringComparison.Ordinal);
        Assert.Contains("readonly rejectSelector?: string | null;", projects, StringComparison.Ordinal);
    }

    [Fact]
    public void UrlRecordWireShapeCarriesCaptureProvenance()
    {
        string audits = File.ReadAllText(AuditsTs);
        Assert.Contains("readonly captureSource?: CaptureSourceWire | null;", audits, StringComparison.Ordinal);
        Assert.Contains("readonly discoverySource?: DiscoverySourceWire | null;", audits, StringComparison.Ordinal);
    }

    [Fact]
    public void RenderTestWireShapeCarriesTheNetworkWaterfall()
    {
        string tools = File.ReadAllText(Path.Combine(ContractsDir, "tools.ts"));
        Assert.Contains("readonly networkWaterfall?: readonly RenderedNetworkEntry[] | null;", tools, StringComparison.Ordinal);
        Assert.Contains("export interface RenderedNetworkEntry", tools, StringComparison.Ordinal);
        // Every RenderedNetworkEntry field is mirrored (CR-031 reads transferredBytes).
        foreach (string field in new[]
        {
            "readonly url: string;",
            "readonly resourceType: string;",
            "readonly method: string;",
            "readonly statusCode: number;",
            "readonly mimeType?: string | null;",
            "readonly transferredBytes?: number;",
            "readonly encodedDataLength?: number;",
            "readonly timingJson?: string | null;",
            "readonly fromCache?: boolean;",
            "readonly fromServiceWorker?: boolean;",
        })
        {
            Assert.Contains(field, tools, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void AuditAndUrlWireShapesCarryTheRenderBrowserIdentity()
    {
        // WP-10-A2 (D-023): the frontend mirror carries the renderBrowser
        // object (architecture 03/03 §5.6.3 browser product and version) on
        // both the audit summary and the URL record summary; AuditDetail and
        // UrlDetail inherit it.
        string audits = File.ReadAllText(AuditsTs);
        Assert.Contains("export interface RenderBrowser", audits, StringComparison.Ordinal);
        Assert.Contains("readonly product: string;", audits, StringComparison.Ordinal);
        Assert.Contains("readonly version: string;", audits, StringComparison.Ordinal);
        Assert.Contains("readonly renderBrowser?: RenderBrowser | null;", audits, StringComparison.Ordinal);
    }

    [Fact]
    public void UrlArtifactsRouteAndResponseMirrorsTheContract()
    {
        // WP-10-A2 (D-023): read-only per-URL render-artifact route and its
        // response DTO exist in the frontend mirrors (UI-13 rendered tab).
        string routes = File.ReadAllText(Path.Combine(ContractsDir, "routes.ts"));
        Assert.Contains(
            "'audits.getUrlArtifacts': { method: 'GET', path: '/api/audits/{id}/urls/{urlId}/artifacts', group: 'audits-url-artifacts', additive: true, enveloped: true }",
            routes,
            StringComparison.Ordinal);

        string map = File.ReadAllText(Path.Combine(ContractsDir, "contracts-map.ts"));
        Assert.Contains(
            "'audits.getUrlArtifacts': RouteContract<EmptyRequest, UrlArtifactsResponse, IdParams & { readonly urlId: string }>;",
            map,
            StringComparison.Ordinal);
        Assert.Contains("UrlArtifactsResponse,", map, StringComparison.Ordinal);

        // The response DTO mirrors every stored artifact + provenance member.
        string audits = File.ReadAllText(AuditsTs);
        Assert.Contains("export interface UrlArtifactsResponse", audits, StringComparison.Ordinal);
        foreach (string field in new[]
        {
            "readonly renderedDom?: string | null;",
            "readonly screenshotBase64?: string | null;",
            "readonly consoleMessages?: readonly ConsoleMessage[] | null;",
            "readonly networkWaterfall?: readonly RenderedNetworkEntry[] | null;",
            "readonly captureSource?: CaptureSourceWire | null;",
            "readonly renderBrowser?: RenderBrowser | null;",
        })
        {
            Assert.Contains(field, audits, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void UrlDetailWireShapeCarriesTheTlsOutcome()
    {
        // WP-12-A2 (D-046): the URL-detail mirror gains the additive tlsOutcome
        // object (§5.4 TLS outcome recorded at fetch); every stored fact is
        // mirrored and the member is optional (null/absent = no TLS facts).
        string audits = File.ReadAllText(AuditsTs);
        Assert.Contains("export interface TlsOutcome {", audits, StringComparison.Ordinal);
        Assert.Contains("readonly tlsOutcome?: TlsOutcome | null;", audits, StringComparison.Ordinal);
        foreach (string field in new[]
        {
            "readonly scheme: string;",
            "readonly tlsVersion?: string | null;",
            "readonly certificateStatus: string;",
            "readonly certificateSubject?: string | null;",
            "readonly certificateIssuer?: string | null;",
            "readonly certificateNotAfter?: IsoTimestamp | null;",
            "readonly handshakeSucceeded: boolean;",
            "readonly failure?: string | null;",
        })
        {
            Assert.Contains(field, audits, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void FindingWireShapeCarriesTheTypedPriorityMembers()
    {
        // WP-12-A3 (D-052/CR-020): business importance and remediation effort are
        // TYPED finding members (never free-form evidence JSON), mirrored on the
        // frontend contract and filterable on the findings list query.
        string audits = File.ReadAllText(AuditsTs);
        Assert.Contains("readonly businessImportance?: number | null;", audits, StringComparison.Ordinal);
        Assert.Contains("readonly remediationEffort?: RemediationEffort | null;", audits, StringComparison.Ordinal);
        Assert.Contains("readonly businessImportance?: number;", audits, StringComparison.Ordinal);
        Assert.Contains("readonly remediationEffort?: RemediationEffort;", audits, StringComparison.Ordinal);

        // The effort vocabulary mirrors the locked contracts enum wire names.
        int start = audits.IndexOf("export type RemediationEffort =", StringComparison.Ordinal);
        Assert.True(start >= 0, "RemediationEffort union is missing from audits.ts.");
        int end = audits.IndexOf(';', start);
        Assert.True(end > start, "RemediationEffort union is not terminated.");
        string[] wire = Regex.Matches(audits[start..end], "'([^']*)'").Select(m => m.Groups[1].Value).ToArray();
        Assert.Equal(Enum.GetValues<FindingRemediationEffort>().Select(EnumWireNames.ToWireValue), wire);
    }

    [Fact]
    public void SegmentWireMirrorMatchesTheLockedCatalog()
    {
        // WP-12-A4 (D-060): the saved-segment mirror declares every locked
        // SegmentWire member and mirrors the source-kind / rule-kind catalogs.
        string segments = File.ReadAllText(Path.Combine(ContractsDir, "segments.ts"));
        foreach (string field in new[]
        {
            "readonly id: EntityId;",
            "readonly name: string;",
            "readonly sourceKind: SegmentSourceKindWire;",
            "readonly ruleTree: SegmentRuleTree;",
            "readonly savedQueryId?: string | null;",
            "readonly count: number;",
            "readonly createdAt: IsoTimestamp;",
            "readonly updatedAt: IsoTimestamp;",
        })
        {
            Assert.Contains(field, segments, StringComparison.Ordinal);
        }

        Assert.Equal(
            SegmentWireCatalog.SourceKinds,
            ExtractConstArray(segments, "SEGMENT_SOURCE_KIND_WIRE_VALUES"));
        Assert.Equal(
            SegmentWireCatalog.RuleKinds,
            ExtractConstArray(segments, "SEGMENT_RULE_KIND_WIRE_VALUES"));

        // The runtime guard the segment picker consumes exists.
        Assert.Contains("export function isSegment(value: unknown): value is Segment", segments, StringComparison.Ordinal);
    }

    /// <summary>Extracts the quoted strings of a frozen `export const NAME = [...] as const` array.</summary>
    private static string[] ExtractConstArray(string source, string constName)
    {
        int start = source.IndexOf($"export const {constName} = [", StringComparison.Ordinal);
        Assert.True(start >= 0, $"{constName} catalog is missing from vocabulary.ts.");
        int end = source.IndexOf("] as const;", start, StringComparison.Ordinal);
        Assert.True(end > start, $"{constName} catalog is not frozen with 'as const'.");
        string block = source[start..end];
        return Regex.Matches(block, "'([^']*)'").Select(m => m.Groups[1].Value).ToArray();
    }

    /// <summary>Walks up from the test output directory until the solution file is found.</summary>
    private static string FindRepoRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "app", "CrawlForge.sln")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException(
            $"Could not locate the repository root (app/CrawlForge.sln) above '{AppContext.BaseDirectory}'.");
    }
}