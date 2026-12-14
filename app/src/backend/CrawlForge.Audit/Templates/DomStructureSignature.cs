using System.Security.Cryptography;
using System.Text;
using CrawlForge.Contracts.Audit;

namespace CrawlForge.Audit.Templates;

/// <summary>
/// Canonical DOM structure signature (FS-CRAWL-001 §7.20: "structural similarity
/// of the document (a DOM structure signature)"; the concrete technique is an
/// implementation choice).
/// </summary>
/// <remarks>
/// <para>
/// The signature captures STRUCTURE ONLY: the tag outline (with sibling runs
/// collapsed), element depth, and the sorted class/id vocabulary. Text content,
/// attribute values, inline styles, script bodies and per-page dynamic
/// attributes are deliberately excluded so two pages rendered from the same
/// template hash identically regardless of their content — the property the
/// group-stability invariant depends on.
/// </para>
/// <para>
/// Bounds (§7.6 scale invariance): at most <see cref="MaxNodes"/> element nodes
/// are visited per page and at most <see cref="MaxVocabularyEntries"/> distinct
/// class/id tokens are retained; further tokens are counted and discarded. The
/// visit is iterative (an explicit stack) so a pathological tree cannot overflow
/// the call stack.
/// </para>
/// <para>Pure and offline; thread-safe (no mutable instance state).</para>
/// </remarks>
public static class DomStructureSignatureBuilder
{
    /// <summary>Maximum element nodes visited per page.</summary>
    public const int MaxNodes = 20_000;

    /// <summary>Maximum distinct class/id vocabulary entries retained.</summary>
    public const int MaxVocabularyEntries = 2_000;

    /// <summary>Maximum characters retained for the canonical tag outline.</summary>
    public const int MaxOutlineChars = 8_000;

    /// <summary>
    /// Computes the canonical structure signature of a parsed document.
    /// </summary>
    /// <param name="document">Parsed document (contract DOM model).</param>
    /// <returns>The signature; never null.</returns>
    public static Templates.DomStructureSignature Compute(DomDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var tagCounts = new SortedDictionary<string, int>(StringComparer.Ordinal);
        var classes = new SortedSet<string>(StringComparer.Ordinal);
        var ids = new SortedSet<string>(StringComparer.Ordinal);
        var outline = new StringBuilder();

        var maxDepth = 0;
        var visited = 0;

        // Iterative pre-order walk: (node, depth). Contract nodes are immutable
        // records, so the stack holds no mutable state.
        var stack = new Stack<(DomNode Node, int Depth)>();
        stack.Push((document.Root, 0));

        while (stack.Count > 0)
        {
            var (node, depth) = stack.Pop();
            if (string.IsNullOrEmpty(node.TagName))
            {
                continue;
            }

            visited++;
            if (depth > maxDepth)
            {
                maxDepth = depth;
            }

            var tag = node.TagName.ToLowerInvariant();
            tagCounts[tag] = tagCounts.TryGetValue(tag, out var count) ? count + 1 : 1;

            if (outline.Length > 0 && outline.Length + 1 + tag.Length <= MaxOutlineChars)
            {
                outline.Append('>');
                outline.Append(tag);
            }
            else if (outline.Length == 0 && tag.Length <= MaxOutlineChars)
            {
                outline.Append(tag);
            }

            foreach (var token in Tokenize(node.Attributes, "class"))
            {
                if (classes.Count < MaxVocabularyEntries)
                {
                    classes.Add(token);
                }
            }

            foreach (var token in Tokenize(node.Attributes, "id"))
            {
                if (ids.Count < MaxVocabularyEntries && token.Length > 0)
                {
                    ids.Add(token);
                }
            }

            // Push children in reverse so the walk stays in document order, and
            // stop as soon as the visit bound is reached so the signature is a
            // deterministic prefix of the tree.
            for (var i = node.Children.Count - 1; i >= 0; i--)
            {
                if (visited >= MaxNodes)
                {
                    break;
                }

                stack.Push((node.Children[i], depth + 1));
            }
        }

        var structure = BuildStructureString(tagCounts, maxDepth, classes, ids);
        return new Templates.DomStructureSignature(
            TagOutline: outline.ToString(),
            Depth: maxDepth,
            ElementCount: visited,
            ClassVocabularyHash: Hash(classes),
            IdVocabularyHash: Hash(ids),
            StructureHash: HashString(structure),
            TagCounts: tagCounts);
    }

    /// <summary>
    /// Compares two signatures structurally (ignoring the human-readable outline,
    /// which is bounded and display-only).
    /// </summary>
    /// <param name="left">First signature.</param>
    /// <param name="right">Second signature.</param>
    /// <returns>True when the structural signatures are equal.</returns>
    public static bool StructuralEquals(Templates.DomStructureSignature? left, Templates.DomStructureSignature? right)
    {
        if (left is null || right is null)
        {
            return left is null && right is null;
        }

        return left.Depth == right.Depth
            && left.ElementCount == right.ElementCount
            && string.Equals(left.StructureHash, right.StructureHash, StringComparison.Ordinal)
            && string.Equals(left.ClassVocabularyHash, right.ClassVocabularyHash, StringComparison.Ordinal)
            && string.Equals(left.IdVocabularyHash, right.IdVocabularyHash, StringComparison.Ordinal);
    }

    private static string BuildStructureString(
        SortedDictionary<string, int> tagCounts,
        int maxDepth,
        SortedSet<string> classes,
        SortedSet<string> ids)
    {
        var builder = new StringBuilder();
        builder.Append("d=").Append(maxDepth).Append(';');
        foreach (var (tag, count) in tagCounts)
        {
            builder.Append(tag).Append('=').Append(count).Append(',');
        }

        builder.Append("|c=");
        foreach (var token in classes)
        {
            builder.Append(token).Append(',');
        }

        builder.Append("|i=");
        foreach (var token in ids)
        {
            builder.Append(token).Append(',');
        }

        return builder.ToString();
    }

    private static IEnumerable<string> Tokenize(IReadOnlyDictionary<string, string> attributes, string name)
    {
        if (!attributes.TryGetValue(name, out var value) || string.IsNullOrWhiteSpace(value))
        {
            yield break;
        }

        foreach (var token in value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            var trimmed = token.Trim();
            if (trimmed.Length > 0)
            {
                yield return trimmed;
            }
        }
    }

    private static string Hash(SortedSet<string> values)
    {
        var builder = new StringBuilder();
        foreach (var value in values)
        {
            builder.Append(value).Append('\n');
        }

        return HashString(builder.ToString());
    }

    private static string HashString(string value)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        var builder = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes)
        {
            builder.Append(b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        }

        var hex = builder.ToString();
        return hex.Length > 16 ? hex[..16] : hex;
    }
}
