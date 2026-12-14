namespace CrawlForge.Audit.Templates;

/// <summary>
/// Template identification (FS-CRAWL-001 §7.20; CAP-E-128 page template
/// identification). Groups HTML URLs into page templates on structural
/// similarity of the document (a DOM structure signature) together with URL path
/// patterns; templates are named by their dominant URL pattern and are
/// user-renameable.
/// </summary>
/// <remarks>
/// <para>
/// Algorithm: build a union-find over the fingerprint set; union every set of
/// pages sharing a structural signature and every set sharing a URL path
/// pattern. A signature group must reach <see cref="TemplateIdentificationOptions.MinGroupSize"/>
/// distinct members and a pattern group must reach
/// <see cref="TemplateIdentificationOptions.MinPatternSupport"/> before it may
/// merge, so a one-off page never invents a template and a genuinely shared
/// template always does.
/// </para>
/// <para>
/// Deterministic by construction: the same fingerprint set always produces the
/// same groups (members ordered by URL id, patterns ordered by support then
/// specificity then ordinal), which is the group-stability invariant proven by
/// <c>TemplateConformanceTests</c> across re-audits. Thread-safe: no mutable
/// instance state; scale-bounded: the union index is O(n) and no page body is
/// held (§7.6).
/// </para>
/// </remarks>
public sealed class TemplateIdentifier
{
    private readonly TemplateIdentificationOptions _options;

    /// <summary>Creates the identifier.</summary>
    /// <param name="options">Grouping options; null uses the §7.20 defaults.</param>
    public TemplateIdentifier(TemplateIdentificationOptions? options = null)
    {
        _options = options ?? TemplateIdentificationOptions.Default;
    }

    /// <summary>
    /// Identifies template groups over the supplied fingerprints.
    /// </summary>
    /// <param name="fingerprints">Per-URL fingerprints (any order).</param>
    /// <returns>
    /// Template groups ordered by descending member count then template key
    /// (ordinal). Singletons are omitted when
    /// <see cref="TemplateIdentificationOptions.MinGroupSize"/> is 2 or more.
    /// </returns>
    public IReadOnlyList<TemplateGroup> Identify(IReadOnlyList<TemplateFingerprintInput> fingerprints)
    {
        ArgumentNullException.ThrowIfNull(fingerprints);

        var pages = fingerprints
            .Where(f => f is not null && !string.IsNullOrWhiteSpace(f.Signature))
            .OrderBy(f => f.UrlId)
            .ToArray();

        if (pages.Length == 0)
        {
            return [];
        }

        var clusters = Cluster(pages);
        var groups = new List<TemplateGroup>(clusters.Count);
        foreach (var members in clusters)
        {
            if (members.Count < Math.Max(1, _options.MinGroupSize))
            {
                continue;
            }

            var dominant = SelectDominantPattern(members);
            var key = string.IsNullOrEmpty(dominant) ? "template-" + members[0].Signature : dominant;
            var name = ResolveName(key, dominant);
            var signatureHashes = members
                .Select(m => m.Signature)
                .Distinct(StringComparer.Ordinal)
                .OrderBy(s => s, StringComparer.Ordinal)
                .ToArray();

            groups.Add(new TemplateGroup(
                TemplateKey: key,
                TemplateName: name,
                MemberCount: members.Count,
                Members: members
                    .Select(m => new TemplateGroupMember(m.UrlId, m.Url, m.PathPattern))
                    .ToArray(),
                DominantPathPatterns: RankPatterns(members),
                SignatureHashes: signatureHashes,
                Renamed: _options.Renames is not null && _options.Renames.ContainsKey(key)));
        }

        return groups
            .OrderByDescending(g => g.MemberCount)
            .ThenBy(g => g.TemplateKey, StringComparer.Ordinal)
            .ToArray();
    }

    /// <summary>
    /// Assigns every supplied URL to its template (§7.20: "every audit assigns
    /// each HTML URL to a page template"), including singletons that are not
    /// reported as shared groups.
    /// </summary>
    /// <param name="fingerprints">Per-URL fingerprints.</param>
    /// <returns>One assignment per fingerprint, ordered by URL id.</returns>
    public IReadOnlyList<TemplateAssignment> Assign(IReadOnlyList<TemplateFingerprintInput> fingerprints)
    {
        ArgumentNullException.ThrowIfNull(fingerprints);

        var pages = fingerprints
            .Where(f => f is not null && !string.IsNullOrWhiteSpace(f.Signature))
            .OrderBy(f => f.UrlId)
            .ToArray();
        if (pages.Length == 0)
        {
            return [];
        }

        var clusters = Cluster(pages);
        var assignments = new List<TemplateAssignment>(pages.Length);
        foreach (var members in clusters)
        {
            var dominant = SelectDominantPattern(members);
            var key = string.IsNullOrEmpty(dominant) ? "template-" + members[0].Signature : dominant;
            var name = ResolveName(key, dominant);
            foreach (var member in members)
            {
                assignments.Add(new TemplateAssignment(
                    member.UrlId, member.Url, key, name, member.Signature));
            }
        }

        return assignments;
    }

    private List<List<TemplateFingerprintInput>> Cluster(TemplateFingerprintInput[] pages)
    {
        var union = new UnionFind(pages.Length);

        // Signature groups: only a signature shared by enough pages merges.
        var bySignature = GroupBy(pages, p => p.Signature);
        foreach (var (_, indexes) in bySignature)
        {
            if (indexes.Count >= Math.Max(1, _options.MinGroupSize))
            {
                union.UnionAll(indexes);
            }
        }

        // Path-pattern groups: a pattern shared by enough pages merges.
        var byPattern = GroupBy(pages, p => p.PathPattern);
        foreach (var (_, indexes) in byPattern)
        {
            if (indexes.Count >= Math.Max(1, _options.MinPatternSupport))
            {
                union.UnionAll(indexes);
            }
        }

        var clusters = new Dictionary<int, List<TemplateFingerprintInput>>();
        for (var i = 0; i < pages.Length; i++)
        {
            var root = union.Find(i);
            if (!clusters.TryGetValue(root, out var members))
            {
                members = [];
                clusters[root] = members;
            }

            members.Add(pages[i]);
        }

        return clusters.Values
            .Select(members => members.OrderBy(m => m.UrlId).ToList())
            .ToList();
    }

    private string SelectDominantPattern(List<TemplateFingerprintInput> members)
    {
        var ranked = RankPatterns(members);
        return ranked.Count == 0 ? string.Empty : ranked[0];
    }

    private IReadOnlyList<string> RankPatterns(List<TemplateFingerprintInput> members)
    {
        return members
            .GroupBy(m => m.PathPattern, StringComparer.Ordinal)
            .Select(group => new { Pattern = group.Key, Count = group.Count() })
            .OrderByDescending(g => g.Count)
            .ThenByDescending(g => Specificity(g.Pattern))
            .ThenBy(g => g.Pattern, StringComparer.Ordinal)
            .Select(g => g.Pattern)
            .ToArray();
    }

    private string ResolveName(string key, string dominant)
    {
        if (_options.Renames is not null
            && _options.Renames.TryGetValue(key, out var renamed)
            && !string.IsNullOrWhiteSpace(renamed))
        {
            return renamed;
        }

        return string.IsNullOrEmpty(dominant) ? key : dominant;
    }

    private static int Specificity(string pattern)
    {
        var literals = 0;
        foreach (var segment in pattern.Split('/', StringSplitOptions.RemoveEmptyEntries))
        {
            if (!string.Equals(segment, "*", StringComparison.Ordinal))
            {
                literals++;
            }
        }

        return literals;
    }

    private static Dictionary<string, List<int>> GroupBy(
        TemplateFingerprintInput[] pages,
        Func<TemplateFingerprintInput, string> keySelector)
    {
        var groups = new Dictionary<string, List<int>>(StringComparer.Ordinal);
        for (var i = 0; i < pages.Length; i++)
        {
            var key = keySelector(pages[i]);
            if (string.IsNullOrEmpty(key))
            {
                continue;
            }

            if (!groups.TryGetValue(key, out var indexes))
            {
                indexes = [];
                groups[key] = indexes;
            }

            indexes.Add(i);
        }

        return groups;
    }

    /// <summary>Deterministic union-find over the fingerprint index.</summary>
    private sealed class UnionFind
    {
        private readonly int[] _parent;
        private readonly int[] _rank;

        public UnionFind(int size)
        {
            _parent = new int[size];
            _rank = new int[size];
            for (var i = 0; i < size; i++)
            {
                _parent[i] = i;
            }
        }

        public int Find(int index)
        {
            var root = index;
            while (_parent[root] != root)
            {
                root = _parent[root];
            }

            while (_parent[index] != root)
            {
                var next = _parent[index];
                _parent[index] = root;
                index = next;
            }

            return root;
        }

        public void Union(int left, int right)
        {
            var a = Find(left);
            var b = Find(right);
            if (a == b)
            {
                return;
            }

            if (_rank[a] < _rank[b])
            {
                (a, b) = (b, a);
            }

            _parent[b] = a;
            if (_rank[a] == _rank[b])
            {
                _rank[a]++;
            }
        }

        public void UnionAll(List<int> indexes)
        {
            if (indexes.Count < 2)
            {
                return;
            }

            var first = indexes[0];
            for (var i = 1; i < indexes.Count; i++)
            {
                Union(first, indexes[i]);
            }
        }
    }
}
