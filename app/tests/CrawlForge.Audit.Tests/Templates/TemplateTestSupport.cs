using CrawlForge.Audit.Templates;
using CrawlForge.Contracts.Audit;
using CrawlForge.Contracts.Common;
using CrawlForge.Contracts.Entities;
using CrawlForge.Contracts.Enums;
using CrawlForge.Contracts.Persistence;

namespace CrawlForge.Audit.Tests.Templates;

/// <summary>
/// Test doubles and builders for the WP-12-05 engine tests (template
/// identification, segments, custom issue rules, finding prioritisation).
/// </summary>
internal static class TemplateTestDom
{
    /// <summary>Builds a DOM node.</summary>
    /// <param name="tag">Tag name.</param>
    /// <param name="attributes">Attributes.</param>
    /// <param name="children">Children.</param>
    /// <param name="text">Direct text.</param>
    /// <returns>The node.</returns>
    public static DomNode Node(
        string tag,
        IReadOnlyDictionary<string, string>? attributes = null,
        IReadOnlyList<DomNode>? children = null,
        string text = "") =>
        new(tag, attributes ?? new Dictionary<string, string>(), children ?? [], text);

    /// <summary>Builds a parsed document.</summary>
    /// <param name="url">Source URL.</param>
    /// <param name="root">Root node.</param>
    /// <returns>The document.</returns>
    public static DomDocument Document(string url, DomNode root) => new(url, root, []);

    /// <summary>
    /// Builds a template-like page: html &gt; head(title) + body &gt; header +
    /// main(article) + footer.
    /// </summary>
    /// <param name="title">Title text.</param>
    /// <param name="articleClass">Article class (structure marker).</param>
    /// <param name="paragraphCount">Paragraph count.</param>
    /// <returns>The document.</returns>
    public static DomDocument TemplatePage(string url, string title, string articleClass = "article", int paragraphCount = 2)
    {
        var paragraphs = Enumerable.Range(0, paragraphCount)
            .Select(i => Node("p", text: "paragraph " + i))
            .ToArray<DomNode>();

        var root = Node("html", new Dictionary<string, string> { ["lang"] = "en" }, new DomNode[]
        {
            Node("head", children: new DomNode[]
            {
                Node("title", text: title),
                Node("meta", new Dictionary<string, string> { ["name"] = "description", ["content"] = "desc" }),
            }),
            Node("body", children: new DomNode[]
            {
                Node("header", new Dictionary<string, string> { ["class"] = "site-header" }, new DomNode[]
                {
                    Node("nav", children: new DomNode[] { Node("a", new Dictionary<string, string> { ["href"] = "/" }, text: "Home") }),
                }),
                Node("main", children: new DomNode[]
                {
                    Node("article", new Dictionary<string, string> { ["class"] = articleClass }, paragraphs),
                }),
                Node("footer", new Dictionary<string, string> { ["class"] = "site-footer" }, new DomNode[]
                {
                    Node("p", text: "footer"),
                }),
            }),
        });

        return Document(url, root);
    }

    /// <summary>
    /// Builds a structurally different page (a landing page with no article).
    /// </summary>
    /// <param name="url">Source URL.</param>
    /// <param name="title">Title text.</param>
    /// <returns>The document.</returns>
    public static DomDocument LandingPage(string url, string title)
    {
        var root = Node("html", new Dictionary<string, string> { ["lang"] = "en" }, new DomNode[]
        {
            Node("head", children: new DomNode[] { Node("title", text: title) }),
            Node("body", children: new DomNode[]
            {
                Node("section", new Dictionary<string, string> { ["class"] = "hero" }, new DomNode[]
                {
                    Node("h1", text: "hero"),
                    Node("a", new Dictionary<string, string> { ["href"] = "/cta" }, text: "Go"),
                }),
            }),
        });

        return Document(url, root);
    }
}

/// <summary>
/// In-memory <see cref="IReadRepository{UrlRecordDto}"/> double with the
/// audit/id filters and id sort used by the site passes.
/// </summary>
internal sealed class InMemoryUrlRepository : IReadRepository<UrlRecordDto>
{
    private readonly object _gate = new();
    private readonly List<UrlRecordDto> _records = [];

    /// <summary>Adds a record.</summary>
    /// <param name="record">Record to add.</param>
    public void Add(UrlRecordDto record)
    {
        lock (_gate)
        {
            _records.Add(record);
        }
    }

    /// <inheritdoc />
    public Task<UrlRecordDto?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_records.FirstOrDefault(r => r.Id == id));
        }
    }

    /// <inheritdoc />
    public Task<PagedResult<UrlRecordDto>> ListAsync(ListQuery query, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            IEnumerable<UrlRecordDto> filtered = _records;
            if (query.Filters is not null)
            {
                foreach (var (field, value) in query.Filters)
                {
                    filtered = field.ToLowerInvariant() switch
                    {
                        "auditid" => filtered.Where(r => r.AuditId.ToString(System.Globalization.CultureInfo.InvariantCulture) == value),
                        "id" => filtered.Where(r => r.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) == value),
                        _ => throw new ArgumentException($"Unknown filter field '{field}' for url_records."),
                    };
                }
            }

            var ordered = filtered.OrderBy(r => r.Id).ToList();
            var items = ordered.Skip(query.Offset).Take(query.Limit).ToList();
            return Task.FromResult(new PagedResult<UrlRecordDto>(items, ordered.Count, query.Offset, query.Limit));
        }
    }
}

/// <summary>
/// In-memory <see cref="IReadRepository{FindingDto}"/> double with the audit/id
/// filters and id sort used by the site passes.
/// </summary>
internal sealed class InMemoryFindingRepository : IReadRepository<FindingDto>
{
    private readonly object _gate = new();
    private readonly List<FindingDto> _findings = [];

    /// <summary>Adds a finding.</summary>
    /// <param name="finding">Finding to add.</param>
    public void Add(FindingDto finding)
    {
        lock (_gate)
        {
            _findings.Add(finding);
        }
    }

    /// <inheritdoc />
    public Task<FindingDto?> GetByIdAsync(long id, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(_findings.FirstOrDefault(f => f.Id == id));
        }
    }

    /// <inheritdoc />
    public Task<PagedResult<FindingDto>> ListAsync(ListQuery query, CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            IEnumerable<FindingDto> filtered = _findings;
            if (query.Filters is not null)
            {
                foreach (var (field, value) in query.Filters)
                {
                    filtered = field.ToLowerInvariant() switch
                    {
                        "auditid" => filtered.Where(f => f.AuditId.ToString(System.Globalization.CultureInfo.InvariantCulture) == value),
                        "id" => filtered.Where(f => f.Id.ToString(System.Globalization.CultureInfo.InvariantCulture) == value),
                        "rulekey" => filtered.Where(f => string.Equals(f.RuleKey, value, StringComparison.Ordinal)),
                        _ => throw new ArgumentException($"Unknown filter field '{field}' for findings."),
                    };
                }
            }

            var ordered = filtered.OrderBy(f => f.Id).ToList();
            var items = ordered.Skip(query.Offset).Take(query.Limit).ToList();
            return Task.FromResult(new PagedResult<FindingDto>(items, ordered.Count, query.Offset, query.Limit));
        }
    }
}

/// <summary>
/// Builders for locked contract DTOs used by the tests.
/// </summary>
internal static class TemplateTestDtos
{
    /// <summary>Builds a stored URL record.</summary>
    /// <param name="id">URL id.</param>
    /// <param name="auditId">Owning audit.</param>
    /// <param name="url">Canonical URL.</param>
    /// <param name="status">Crawl status class.</param>
    /// <param name="isIndexable">Indexability verdict.</param>
    /// <returns>The record.</returns>
    public static UrlRecordDto Url(
        long id,
        long auditId,
        string url,
        CrawlStatusClass status = CrawlStatusClass.Success,
        bool isIndexable = true)
    {
        var uri = new Uri(url);
        return new UrlRecordDto(
            Id: id,
            AuditId: auditId,
            CanonicalUrl: url,
            Host: uri.Host,
            Path: uri.AbsolutePath,
            Depth: uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Length,
            DiscoverySource: DiscoverySource.Seed,
            StatusClass: status,
            FinalStatusCode: status == CrawlStatusClass.Success ? 200 : 404,
            RedirectTargetUrl: null,
            ContentType: "text/html",
            SizeBytes: 2048,
            TimingJson: null,
            RobotsState: RobotsState.Allowed,
            IndexabilityFlags: IndexabilityFlags.None,
            IsIndexable: isIndexable);
    }

    /// <summary>Builds a persisted finding.</summary>
    /// <param name="id">Finding id.</param>
    /// <param name="auditId">Owning audit.</param>
    /// <param name="ruleKey">Rule key.</param>
    /// <param name="urlId">Affected URL; null for site-wide.</param>
    /// <param name="severity">Severity.</param>
    /// <param name="evidenceJson">Evidence payload.</param>
    /// <param name="isSuppressed">Suppression flag.</param>
    /// <returns>The finding.</returns>
    public static FindingDto Finding(
        long id,
        long auditId,
        string ruleKey,
        long? urlId,
        FindingSeverity severity = FindingSeverity.Warning,
        string? evidenceJson = null,
        bool isSuppressed = false) =>
        new(
            Id: id,
            AuditId: auditId,
            RuleKey: ruleKey,
            Category: AuditCategory.Content,
            Severity: severity,
            UrlId: urlId,
            EvidenceJson: evidenceJson ?? "{}",
            RecommendationKey: "rec." + ruleKey,
            IsSuppressed: isSuppressed);

    /// <summary>Builds a fingerprint input.</summary>
    /// <param name="urlId">URL id.</param>
    /// <param name="url">Canonical URL.</param>
    /// <param name="signature">Structural signature.</param>
    /// <returns>The fingerprint.</returns>
    public static TemplateFingerprintInput Fingerprint(long urlId, string url, string signature)
    {
        var facts = UrlPathPattern.Extract(url);
        return new TemplateFingerprintInput(
            urlId, url, signature, facts.Pattern, facts.Depth, facts.HasQuery, facts.QueryParameterNames);
    }

    /// <summary>Computes a fingerprint from a parsed document.</summary>
    /// <param name="urlId">URL id.</param>
    /// <param name="document">Parsed document.</param>
    /// <returns>The fingerprint.</returns>
    public static TemplateFingerprintInput Fingerprint(long urlId, DomDocument document)
    {
        var signature = DomStructureSignatureBuilder.Compute(document).StructureHash;
        var facts = UrlPathPattern.Extract(document.Url);
        return new TemplateFingerprintInput(
            urlId, document.Url, signature, facts.Pattern, facts.Depth, facts.HasQuery, facts.QueryParameterNames);
    }
}
