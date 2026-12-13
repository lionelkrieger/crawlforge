using System.Text.Json;
using CrawlForge.Audit.Pipeline;
using CrawlForge.Audit.Security;
using CrawlForge.Audit.Tests.Security.Support;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Constants;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;
using Xunit;

namespace CrawlForge.Audit.Tests.Security;

/// <summary>
/// WP-12-03 security wire conformance (FS-CRAWL-001 §7.4 Security &amp;
/// protocol row as amended by CR-017/D-017; CAP-D2-111…CAP-D2-117 + CAP-D2-X01).
/// </summary>
/// <remarks>
/// <para>
/// The producer is the REAL <see cref="SecurityRuleAnalyzer"/> composed through
/// the REAL <see cref="AuditRuleHost"/> (plus the REAL
/// <see cref="SecuritySiteAnalyzer"/> site pass for the site-wide redirect
/// check). The consumer is the REAL <see cref="SecurityFindingPersistence"/>
/// writing through the REAL locked generic repositories into a real migrated
/// SQLite database, read back through the same read surface the REST explorer
/// uses. Nothing is asserted from builder-supplied inputs; the only boundary
/// that is not the product's own code is the SQLite engine itself.
/// </para>
/// <para>
/// <b>WP-12-03 reopen (2026-12-13, D-046/D-048):</b> CAP-D2-112 (certificate
/// validity) and CAP-D2-118 (basic TLS configuration) are ARMED. The serialized
/// WP-12-A2 amendment (cb35775: HttpFetchResult.TlsOutcomeJson + url_records
/// .tls_outcome_json, migration v8) landed the fact carrier; the two options now
/// default to <c>true</c>.
/// <see cref="CertificateAndTlsChecks_ArmedButSilentWithoutFacts"/> proves the
/// per-URL pass still never emits a certificate/TLS key from page context, that
/// real transport facts fire the checks, and that absent facts stay silent.
/// <c>TlsOutcomeConformanceTests</c> is the amendment's own producer→wire suite;
/// <c>TlsOutcomeFactAdapterTests</c> covers the JSON→fact mapping.
/// </para>
/// </remarks>
public sealed class SecurityFindingConformanceTests
{
    private const string PageHtml = """
        <html lang="en"><head>
          <title>Security conformance</title>
          <link rel="stylesheet" href="/site.css">
        </head><body>
          <main><h1>Security fixture</h1><p>Measured body copy.</p></main>
          <script src="/app.js"></script>
        </body></html>
        """;

    private static async Task<(SecuritySqliteStack Stack, long AuditId, long ProjectId, long UrlId)> NewStackWithUrlAsync(
        string path = "/page",
        string? timingJson = null,
        string? redirectTargetUrl = null,
        string? canonicalUrl = null)
    {
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, projectId, _) = await stack.CreateAuditAsync();
        var url = await stack.CreateUrlAsync(auditId, path, timingJson, redirectTargetUrl: redirectTargetUrl, canonicalUrl: canonicalUrl);
        return (stack, auditId, projectId, url.Id);
    }

    private static AuditRuleHost Host(SecurityRuleAnalyzer analyzer) => new(
        [analyzer],
        new RuleHostOptions { EnabledCategories = new HashSet<AuditCategory> { AuditCategory.SecurityAndProtocol } });

    /// <summary>
    /// The fixture trap shape (mixed-content): an HTTPS-served page referencing an
    /// insecure image reaches the real persisted-finding consumer with the locked
    /// category, the mixed-content rule key and the evidence a remediation needs.
    /// </summary>
    [Fact]
    public async Task MixedContent_OnHttpsPage_ReachesTheRealConsumer()
    {
        var (stack, auditId, projectId, urlId) = await NewStackWithUrlAsync("/pages/mixed-content.html");
        const string html = """
            <html lang="en"><head><title>Mixed content</title></head><body>
              <h1>Mixed content</h1>
              <img src="http://127.0.0.1:47312/static/pixel.png" alt="insecure image">
            </body></html>
            """;

        var context = SecurityContexts.Create(html: html, fetch: SecurityContexts.Fetch());
        var analyzer = new SecurityRuleAnalyzer();
        var drafts = await Host(analyzer).AnalyzeAsync(context);

        var mixed = drafts.Single(draft => draft.RuleKey == SecurityRuleKeys.MixedContent);
        Assert.Equal(FindingSeverity.Warning, mixed.Severity);
        Assert.Equal(AuditCategory.SecurityAndProtocol, mixed.Category);
        Assert.Equal(urlId, mixed.UrlId);

        var persisted = await new SecurityFindingPersistence(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, drafts);
        Assert.Equal(drafts.Count, persisted.Count);

        var page = await stack.Findings.ListAsync(new ListQuery(
            Limit: 1000,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["urlId"] = urlId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));

        var row = Assert.Single(page.Items, finding => finding.RuleKey == SecurityRuleKeys.MixedContent);
        Assert.Equal(urlId, row.UrlId);
        Assert.Equal("securityandprotocol", EnumWireNames.ToWireValue(row.Category));

        using var evidence = JsonDocument.Parse(row.EvidenceJson);
        Assert.Equal("mixed-content", evidence.RootElement.GetProperty("check").GetString());
        Assert.Equal("img", evidence.RootElement.GetProperty("tag").GetString());
        Assert.Equal(
            "http://127.0.0.1:47312/static/pixel.png",
            evidence.RootElement.GetProperty("resolvedUrl").GetString());
        Assert.Equal("passive", evidence.RootElement.GetProperty("context").GetString());
        // §7.5 first-seen audit reference is carried through the real emitter.
        Assert.Equal(auditId, evidence.RootElement.GetProperty("firstSeenAuditId").GetInt64());
    }

    /// <summary>
    /// HTTPS page with an active insecure resource (script) is Error severity,
    /// while a passive one is Warning — the §7.4 mixed-content split.
    /// </summary>
    [Fact]
    public async Task MixedContent_ActiveResource_IsErrorSeverity()
    {
        const string html = """
            <html lang="en"><head><title>Active mixed content</title>
              <script src="http://cdn.test/app.js"></script>
            </head><body><h1>Active</h1></body></html>
            """;

        var context = SecurityContexts.Create(html: html, fetch: SecurityContexts.Fetch());
        var drafts = await new SecurityRuleAnalyzer().AnalyzeAsync(context);

        var mixed = drafts.Single(draft => draft.RuleKey == SecurityRuleKeys.MixedContent);
        Assert.Equal(FindingSeverity.Error, mixed.Severity);
    }

    /// <summary>
    /// Missing/weak security headers and version-disclosing headers reach the
    /// real consumer (CAP-D2-113 + CAP-D2-117 header disclosure).
    /// </summary>
    [Fact]
    public async Task Headers_AndHeaderDisclosure_ReachTheRealConsumer()
    {
        var (stack, auditId, projectId, urlId) = await NewStackWithUrlAsync("/headers");
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["content-type"] = "text/html",
            ["server"] = "nginx/1.25.3",
            ["x-powered-by"] = "PHP/8.2",
            ["strict-transport-security"] = "max-age=300",
            ["x-content-type-options"] = "nosniff",
        };

        var context = SecurityContexts.Create(
            html: PageHtml,
            fetch: SecurityContexts.Fetch(headers: headers));
        var drafts = await new SecurityRuleAnalyzer().AnalyzeAsync(context);

        await new SecurityFindingPersistence(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, drafts);

        var page = await stack.Findings.ListAsync(new ListQuery(
            Limit: 1000,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));

        var headerRow = Assert.Single(page.Items, finding => finding.RuleKey == SecurityRuleKeys.SecurityHeaders);
        using var headerEvidence = JsonDocument.Parse(headerRow.EvidenceJson);
        var missing = headerEvidence.RootElement.GetProperty("missing").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.Contains("content-security-policy", missing);
        Assert.Contains("x-frame-options", missing);
        Assert.Contains("referrer-policy", missing);
        Assert.Contains("permissions-policy", missing);
        // HSTS present but below the configured minimum → weak, not missing.
        Assert.DoesNotContain("strict-transport-security", missing);
        var weak = headerEvidence.RootElement.GetProperty("weak").EnumerateArray().ToArray();
        var hsts = Assert.Single(weak, element => element.GetProperty("name").GetString() == "strict-transport-security");
        Assert.Equal(300, hsts.GetProperty("maxAge").GetInt64());

        var disclosure = page.Items.Where(finding => finding.RuleKey == SecurityRuleKeys.InformationDisclosure).ToArray();
        Assert.Equal(2, disclosure.Length);
        Assert.All(disclosure, finding => Assert.Equal("header", JsonDocument.Parse(finding.EvidenceJson).RootElement.GetProperty("kind").GetString()));
    }

    /// <summary>
    /// An HTTP-served page referencing an external insecure resource reaches the
    /// real consumer (CAP-D2-116).
    /// </summary>
    [Fact]
    public async Task InsecureExternalResource_OnHttpPage_ReachesTheRealConsumer()
    {
        var (stack, auditId, projectId, urlId) = await NewStackWithUrlAsync(
            "/insecure",
            timingJson: SecurityContexts.Timing("http://target.test/insecure"));
        const string html = """
            <html lang="en"><head><title>Insecure external</title></head><body>
              <h1>Insecure</h1>
              <img src="http://cdn.example.net/logo.png" alt="external">
              <img src="/static/local.png" alt="local">
            </body></html>
            """;

        var context = SecurityContexts.Create(
            html: html,
            url: SecurityContexts.Url(urlId, auditId, "http://target.test/insecure", SecurityContexts.Timing("http://target.test/insecure")),
            fetch: SecurityContexts.Fetch(finalUrl: "http://target.test/insecure", headers: null));
        var drafts = await new SecurityRuleAnalyzer().AnalyzeAsync(context);

        var insecure = drafts.Single(draft => draft.RuleKey == SecurityRuleKeys.InsecureResource);
        Assert.Equal(FindingSeverity.Warning, insecure.Severity);

        await new SecurityFindingPersistence(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, drafts);

        var page = await stack.Findings.ListAsync(new ListQuery(
            Limit: 1000,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["urlId"] = urlId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));

        // Only the EXTERNAL insecure resource is reported; the same-host one is
        // covered by the non-HTTPS-page finding.
        var row = Assert.Single(page.Items, finding => finding.RuleKey == SecurityRuleKeys.InsecureResource);
        using var evidence = JsonDocument.Parse(row.EvidenceJson);
        Assert.Equal("cdn.example.net", evidence.RootElement.GetProperty("host").GetString());
        Assert.Contains(SecurityRuleKeys.HttpsUsage, page.Items.Select(finding => finding.RuleKey));
    }

    /// <summary>
    /// Cookie security attributes (CAP-D2-115) flow from the flow-1 jar's
    /// observation shape into the real consumer. The jar itself is read-only and
    /// outside this workpiece; the adapter contract is a verbatim copy (handoff).
    /// </summary>
    [Fact]
    public async Task CookieAttributes_FromJarFacts_ReachTheRealConsumer()
    {
        var (stack, auditId, projectId, urlId) = await NewStackWithUrlAsync("/cookies");
        var facts = new[]
        {
            new CookieSecurityFact(
                Name: "session",
                Domain: "target.test",
                Path: "/",
                Secure: false,
                HttpOnly: false,
                SameSite: null,
                IsSession: true,
                ExpiresAt: null,
                SourceUrl: "https://target.test/cookies",
                ObservedAt: DateTimeOffset.Parse("2026-12-13T10:00:00Z")),
            new CookieSecurityFact(
                Name: "prefs",
                Domain: "target.test",
                Path: "/",
                Secure: true,
                HttpOnly: true,
                SameSite: "Lax",
                IsSession: false,
                ExpiresAt: DateTimeOffset.Parse("2027-01-01T00:00:00Z"),
                SourceUrl: "https://target.test/cookies",
                ObservedAt: DateTimeOffset.Parse("2026-12-13T10:00:00Z")),
        };

        var drafts = await new SecurityRuleAnalyzer().AnalyzeCookiesAsync(urlId, facts);
        var cookie = Assert.Single(drafts);
        Assert.Equal(SecurityRuleKeys.CookieAttributes, cookie.RuleKey);
        Assert.Equal(FindingSeverity.Warning, cookie.Severity);

        var persisted = await new SecurityFindingPersistence(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, drafts);
        var row = Assert.Single(persisted);

        using var evidence = JsonDocument.Parse(row.EvidenceJson);
        Assert.Equal("cookie-attributes", evidence.RootElement.GetProperty("check").GetString());
        Assert.Equal("session", evidence.RootElement.GetProperty("name").GetString());
        var issues = evidence.RootElement.GetProperty("issues").EnumerateArray().Select(e => e.GetString()).ToArray();
        Assert.Equal(new[] { "secure", "http-only", "samesite-missing" }, issues);
        Assert.Equal(auditId, evidence.RootElement.GetProperty("firstSeenAuditId").GetInt64());
    }

    /// <summary>
    /// The site-wide pass emits ONE site-wide finding (UrlId = null) when the
    /// audit serves a page over HTTP without an HTTP→HTTPS redirect, and none
    /// when the recorded fetch outcome ends on HTTPS.
    /// </summary>
    [Fact]
    public async Task SitePass_AbsentHttpsRedirect_IsSiteWideAndEvidenceBounded()
    {
        var (stack, auditId, projectId, _) = await NewStackWithUrlAsync(
            "/http-page",
            timingJson: SecurityContexts.Timing("http://target.test/http-page"),
            canonicalUrl: "http://target.test/http-page");
        var analyzer = new SecuritySiteAnalyzer(stack.Urls);

        var findings = await analyzer.AnalyzeSiteAsync(auditId);
        var finding = Assert.Single(findings);
        Assert.Null(finding.UrlId);
        Assert.Equal(SecurityRuleKeys.HttpsUsage, finding.RuleKey);
        Assert.Equal(AuditCategory.SecurityAndProtocol, finding.Category);

        var persisted = await new SecurityFindingPersistence(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, findings);
        var row = Assert.Single(persisted);
        Assert.Null(row.UrlId);

        using var evidence = JsonDocument.Parse(row.EvidenceJson);
        Assert.Equal("missing-https-redirect", evidence.RootElement.GetProperty("check").GetString());
        Assert.Equal(1, evidence.RootElement.GetProperty("affectedCount").GetInt32());
        Assert.Equal(auditId, evidence.RootElement.GetProperty("auditId").GetInt64());
    }

    /// <summary>
    /// A page whose HTTP source was redirected to HTTPS is served over HTTPS: no
    /// non-HTTPS finding and no absent-redirect finding. This is the guard on the
    /// served-URL resolution (url_records.timing_json.finalUrl).
    /// </summary>
    [Fact]
    public async Task HttpSourceRedirectedToHttps_IsServedOverHttps()
    {
        var (stack, auditId, projectId, _) = await NewStackWithUrlAsync(
            "/redirected",
            timingJson: SecurityContexts.Timing("https://target.test/redirected"));
        const string html = """
            <html lang="en"><head><title>Redirected</title></head><body><h1>Redirected</h1></body></html>
            """;

        var url = SecurityContexts.Url(
            1, auditId, "http://target.test/redirected", SecurityContexts.Timing("https://target.test/redirected"));
        var context = SecurityContexts.Create(
            html: html,
            url: url,
            fetch: SecurityContexts.Fetch(
                finalUrl: "http://target.test/redirected",
                headers: SecurityContexts.FullHeaderSet()));
        var drafts = await new SecurityRuleAnalyzer().AnalyzeAsync(context);

        Assert.DoesNotContain(drafts, draft => draft.RuleKey == SecurityRuleKeys.HttpsUsage);
        Assert.DoesNotContain(drafts, draft => draft.RuleKey == SecurityRuleKeys.MixedContent);

        var siteFindings = await new SecuritySiteAnalyzer(stack.Urls).AnalyzeSiteAsync(auditId);
        Assert.DoesNotContain(siteFindings, finding => finding.EvidenceJson.Contains("missing-https-redirect"));

        await new SecurityFindingPersistence(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, drafts);
        var persisted = await stack.Findings.ListAsync(new ListQuery(
            Limit: 100,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));
        Assert.Empty(persisted.Items);
    }

    /// <summary>
    /// An HTTPS page with an insecure form action reports the dedicated
    /// insecure-form-action check (§7.4) and NOT a mixed-content row for the same
    /// element.
    /// </summary>
    [Fact]
    public async Task InsecureFormAction_OnHttpsPage_IsReportedWithoutMixedContentDuplicate()
    {
        var (stack, auditId, projectId, urlId) = await NewStackWithUrlAsync("/form");
        const string html = """
            <html lang="en"><head><title>Form</title></head><body>
              <h1>Form</h1>
              <form method="post" action="http://target.test/submit"><input name="q"></form>
            </body></html>
            """;

        var context = SecurityContexts.Create(html: html, fetch: SecurityContexts.Fetch());
        var drafts = await new SecurityRuleAnalyzer().AnalyzeAsync(context);

        var form = Assert.Single(drafts, draft => draft.RuleKey == SecurityRuleKeys.HttpsUsage);
        using var evidence = JsonDocument.Parse(form.EvidenceJson);
        Assert.Equal("insecure-form-action", evidence.RootElement.GetProperty("check").GetString());
        Assert.Equal(FindingSeverity.Error, form.Severity);
        Assert.DoesNotContain(drafts, draft => draft.RuleKey == SecurityRuleKeys.MixedContent);

        await new SecurityFindingPersistence(stack.Suppressions, stack.Findings)
            .EmitAsync(auditId, projectId, drafts);
        var page = await stack.Findings.ListAsync(new ListQuery(
            Limit: 100,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["urlId"] = urlId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));
        Assert.Single(page.Items, finding => finding.RuleKey == SecurityRuleKeys.HttpsUsage);
    }

    /// <summary>
    /// WP-12-03 reopen (D-046/D-048): the certificate/TLS checks are armed by
    /// default, but they fire ONLY from real transport facts. The per-URL pass
    /// never emits those keys from page context; an empty or NotMeasured fact
    /// list stays silent; a genuine observation produces the certificate and
    /// weak-TLS findings.
    /// </summary>
    [Fact]
    public async Task CertificateAndTlsChecks_ArmedButSilentWithoutFacts()
    {
        Assert.True(SecurityRuleOptions.Default.CertificateValidity);
        Assert.True(SecurityRuleOptions.Default.TlsConfiguration);

        // The per-URL pass judges the page, not the transport: it never emits a
        // certificate/TLS key even with the checks armed.
        var context = SecurityContexts.Create(html: PageHtml, fetch: SecurityContexts.Fetch());
        var perUrl = await new SecurityRuleAnalyzer().AnalyzeAsync(context);
        Assert.DoesNotContain(perUrl, draft => draft.RuleKey == SecurityRuleKeys.CertificateValidity);
        Assert.DoesNotContain(perUrl, draft => draft.RuleKey == SecurityRuleKeys.TlsConfiguration);

        var analyzer = new SecurityRuleAnalyzer();

        // No observation -> silent (never invent a verdict).
        Assert.Empty(await analyzer.AnalyzeTransportAsync(1, []));
        var notMeasured = new SecurityTransportFact(
            Url: "https://target.test/", Scheme: "https", TlsVersion: null,
            CertificateStatus: CertificateStatus.NotMeasured, CertificateSubject: null,
            CertificateIssuer: null, CertificateNotAfter: null,
            HandshakeSucceeded: null, Failure: null);
        Assert.Empty(await analyzer.AnalyzeTransportAsync(1, [notMeasured]));

        // A real observation fires both checks: an expired certificate (Error)
        // and a below-floor TLS version (Warning).
        var facts = new[]
        {
            new SecurityTransportFact(
                Url: "https://target.test/",
                Scheme: "https",
                TlsVersion: "1.0",
                CertificateStatus: CertificateStatus.Expired,
                CertificateSubject: "CN=target.test",
                CertificateIssuer: "CN=Test CA",
                CertificateNotAfter: DateTimeOffset.UtcNow.AddDays(-5),
                HandshakeSucceeded: true,
                Failure: null),
        };
        var transport = await analyzer.AnalyzeTransportAsync(1, facts);
        Assert.Contains(transport, draft => draft.RuleKey == SecurityRuleKeys.CertificateValidity && draft.Severity == FindingSeverity.Error);
        Assert.Contains(transport, draft => draft.RuleKey == SecurityRuleKeys.TlsConfiguration && draft.Severity == FindingSeverity.Warning);
    }

    /// <summary>
    /// CAP-D2-X01 WAF specialist data binding: the REAL persisted
    /// <see cref="WafDetectionDto"/> rows (WP-09-02 producer shape, including the
    /// camelCase evidence payload) bind onto the specialist surface with provider,
    /// confidence and facets.
    /// </summary>
    [Fact]
    public async Task WafDetections_BindOntoTheSpecialistSurfaceData()
    {
        var stack = new SecuritySqliteStack();
        await stack.InitializeAsync();
        var (auditId, _, _) = await stack.CreateAuditAsync();
        var url = await stack.CreateUrlAsync(auditId, "/waf");

        const string evidenceJson =
            """{"confidence":0.93,"matchedFacets":["header","cookie"],"providerName":"Cloudflare","challengeClassName":"ManagedChallenge"}""";
        await stack.WafDetections.CreateAsync(new WafDetectionDto(
            Id: 0,
            AuditId: auditId,
            UrlId: url.Id,
            Provider: WafProvider.Cloudflare,
            ChallengeClass: WafChallengeClass.ManagedChallenge,
            EvidenceJson: evidenceJson,
            SignatureKey: "cf-chl-managed",
            ResolvedByRendering: false,
            DetectedAt: DateTimeOffset.Parse("2026-12-13T10:00:00Z")));

        var rows = await stack.WafDetections.ListAsync(new ListQuery(
            Limit: 100,
            Filters: new Dictionary<string, string>
            {
                ["auditId"] = auditId.ToString(System.Globalization.CultureInfo.InvariantCulture),
            }));

        var summary = WafSpecialistSurface.Build(rows.Items, new Dictionary<long, string> { [url.Id] = url.CanonicalUrl });

        var detection = Assert.Single(summary.Detections);
        Assert.Equal("cloudflare", detection.Provider);
        Assert.Equal("managed-challenge", detection.ChallengeClass);
        Assert.Equal(0.93, detection.Confidence);
        Assert.Equal(["cookie", "header"], detection.Facets);
        Assert.Equal("cf-chl-managed", detection.SignatureKey);
        Assert.Equal(url.CanonicalUrl, detection.CanonicalUrl);
        Assert.Equal(1, summary.Total);
        Assert.Equal(1, summary.ByProvider["cloudflare"]);
        Assert.Equal(1, summary.ByChallengeClass["managed-challenge"]);
    }
}
