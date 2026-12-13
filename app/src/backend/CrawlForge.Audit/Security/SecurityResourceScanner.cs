using CrawlForge.Contracts.Audit;

namespace CrawlForge.Audit.Security;

/// <summary>
/// Scans a parsed document for subresource references relevant to the security
/// rules (CAP-D2-114 mixed content, CAP-D2-116 insecure external resources):
/// images, scripts, stylesheets, frames, media, objects, icons, prefetch hints
/// and form actions. Pure and offline — a function of the stored document tree,
/// so re-audits recompute identically (§9.6).
/// </summary>
/// <remarks>
/// The scan is intentionally reference-only: URL resolution, scheme
/// determination and host comparison happen in <see cref="SecurityRuleAnalyzer"/>
/// so the scanner stays a pure DOM walk. <c>srcset</c> candidate lists are
/// expanded (each candidate is a reference). Anchor <c>href</c> values are NOT
/// subresources and are excluded (navigation, not mixed content).
/// </remarks>
public static class SecurityResourceScanner
{
    /// <summary>Scans the document in document order.</summary>
    /// <param name="document">Parsed (or rendered) document.</param>
    /// <returns>Declared resource references; empty when the document is null-safe.</returns>
    public static IReadOnlyList<SecurityResourceReference> Scan(DomDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        var references = new List<SecurityResourceReference>();
        Visit(document.Root, references);
        return references;
    }

    private static void Visit(DomNode node, List<SecurityResourceReference> references)
    {
        foreach (var reference in ForNode(node))
        {
            references.Add(reference);
        }

        foreach (var child in node.Children)
        {
            Visit(child, references);
        }
    }

    private static IEnumerable<SecurityResourceReference> ForNode(DomNode node)
    {
        switch (node.TagName)
        {
            case "img":
                foreach (var reference in Image(node, "src"))
                {
                    yield return reference;
                }

                foreach (var reference in Srcset(node, SecurityResourceKind.Image))
                {
                    yield return reference;
                }

                break;

            case "script":
                foreach (var reference in Simple(node, "src", SecurityResourceKind.Script, SecurityResourceContext.Active))
                {
                    yield return reference;
                }

                break;

            case "iframe":
            case "frame":
                foreach (var reference in Simple(node, "src", SecurityResourceKind.Frame, SecurityResourceContext.Active))
                {
                    yield return reference;
                }

                break;

            case "object":
                foreach (var reference in Simple(node, "data", SecurityResourceKind.Object, SecurityResourceContext.Active))
                {
                    yield return reference;
                }

                break;

            case "embed":
                foreach (var reference in Simple(node, "src", SecurityResourceKind.Object, SecurityResourceContext.Active))
                {
                    yield return reference;
                }

                break;

            case "link":
                foreach (var reference in Link(node))
                {
                    yield return reference;
                }

                break;

            case "source":
                foreach (var reference in Simple(node, "src", SecurityResourceKind.Media, SecurityResourceContext.Passive))
                {
                    yield return reference;
                }

                foreach (var reference in Srcset(node, SecurityResourceKind.Media))
                {
                    yield return reference;
                }

                break;

            case "video":
                foreach (var reference in Simple(node, "src", SecurityResourceKind.Media, SecurityResourceContext.Passive))
                {
                    yield return reference;
                }

                foreach (var reference in Simple(node, "poster", SecurityResourceKind.Image, SecurityResourceContext.Passive))
                {
                    yield return reference;
                }

                break;

            case "audio":
                foreach (var reference in Simple(node, "src", SecurityResourceKind.Media, SecurityResourceContext.Passive))
                {
                    yield return reference;
                }

                break;

            case "track":
                foreach (var reference in Simple(node, "src", SecurityResourceKind.Media, SecurityResourceContext.Passive))
                {
                    yield return reference;
                }

                break;

            case "input":
                if (string.Equals(GetAttribute(node, "type"), "image", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (var reference in Simple(node, "src", SecurityResourceKind.Image, SecurityResourceContext.Passive))
                    {
                        yield return reference;
                    }
                }

                break;

            case "form":
                foreach (var reference in Simple(node, "action", SecurityResourceKind.FormAction, SecurityResourceContext.Active))
                {
                    yield return reference;
                }

                break;
        }
    }

    private static IEnumerable<SecurityResourceReference> Link(DomNode node)
    {
        var href = GetAttribute(node, "href");
        if (string.IsNullOrWhiteSpace(href))
        {
            yield break;
        }

        var rel = GetAttribute(node, "rel");
        var relations = rel.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (relations.Any(r => string.Equals(r, "stylesheet", StringComparison.OrdinalIgnoreCase)))
        {
            yield return new SecurityResourceReference("link", "href", href, SecurityResourceKind.StyleSheet, SecurityResourceContext.Active);
            yield break;
        }

        if (relations.Any(r => string.Equals(r, "icon", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(r, "shortcut", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(r, "apple-touch-icon", StringComparison.OrdinalIgnoreCase)))
        {
            yield return new SecurityResourceReference("link", "href", href, SecurityResourceKind.Icon, SecurityResourceContext.Passive);
            yield break;
        }

        if (relations.Any(r => string.Equals(r, "preconnect", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(r, "dns-prefetch", StringComparison.OrdinalIgnoreCase)))
        {
            yield return new SecurityResourceReference("link", "href", href, SecurityResourceKind.Prefetch, SecurityResourceContext.Passive);
            yield break;
        }

        if (relations.Any(r => string.Equals(r, "preload", StringComparison.OrdinalIgnoreCase)))
        {
            var kind = string.Equals(GetAttribute(node, "as"), "script", StringComparison.OrdinalIgnoreCase)
                ? SecurityResourceKind.Script
                : string.Equals(GetAttribute(node, "as"), "style", StringComparison.OrdinalIgnoreCase)
                    ? SecurityResourceKind.StyleSheet
                    : string.Equals(GetAttribute(node, "as"), "image", StringComparison.OrdinalIgnoreCase)
                        ? SecurityResourceKind.Image
                        : SecurityResourceKind.Other;
            var context = kind is SecurityResourceKind.Script or SecurityResourceKind.StyleSheet
                ? SecurityResourceContext.Active
                : SecurityResourceContext.Passive;
            yield return new SecurityResourceReference("link", "href", href, kind, context);
        }
    }

    private static IEnumerable<SecurityResourceReference> Image(DomNode node, string attribute)
    {
        foreach (var reference in Simple(node, attribute, SecurityResourceKind.Image, SecurityResourceContext.Passive))
        {
            yield return reference;
        }
    }

    private static IEnumerable<SecurityResourceReference> Simple(
        DomNode node,
        string attribute,
        SecurityResourceKind kind,
        SecurityResourceContext context)
    {
        var value = GetAttribute(node, attribute);
        if (!string.IsNullOrWhiteSpace(value))
        {
            yield return new SecurityResourceReference(node.TagName, attribute, value, kind, context);
        }
    }

    private static IEnumerable<SecurityResourceReference> Srcset(DomNode node, SecurityResourceKind kind)
    {
        var value = GetAttribute(node, "srcset");
        if (string.IsNullOrWhiteSpace(value))
        {
            yield break;
        }

        foreach (var candidate in value.Split(','))
        {
            var url = candidate.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(url))
            {
                yield return new SecurityResourceReference(node.TagName, "srcset", url, kind, SecurityResourceContext.Passive);
            }
        }
    }

    private static string GetAttribute(DomNode node, string name) =>
        node.Attributes.TryGetValue(name, out var value) ? value : string.Empty;
}
