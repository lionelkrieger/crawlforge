using System.Globalization;
using System.Text.RegularExpressions;
using CrawlForge.Contracts.Audit;

namespace CrawlForge.Audit.Accessibility.Rules;

/// <summary>
/// Mobile-friendliness rule set (FS-CRAWL-001 §7.10 rule families; CAP-C-093
/// viewport, CAP-C-094 responsive, CAP-C-X01 tap targets / font legibility /
/// content-to-viewport fit). Static checks run on the effective document;
/// geometry checks run on the rendered tree and are reported as
/// requires-rendering notices by the analyzer when rendering is off.
/// </summary>
/// <remarks>
/// The contract DOM carries no layout geometry, so geometry derives from
/// explicit dimensions (width/height attributes, inline px styles) and sibling
/// margins — deterministic offline heuristics over the stored DOM. Defaults
/// emulate a 390 px mobile viewport with 48 px tap targets and a 12 px minimum
/// font size (implementation choice per §7.10).
/// </remarks>
internal static partial class MobileFriendlinessRule
{
    /// <summary>Emulated mobile viewport width in CSS pixels.</summary>
    public const int DefaultViewportWidth = 390;

    /// <summary>Minimum recommended tap-target dimension in CSS pixels.</summary>
    public const int MinTapTargetSize = 48;

    /// <summary>Minimum recommended spacing between adjacent tap targets.</summary>
    public const int MinTapTargetSpacing = 8;

    /// <summary>Minimum legible font size in CSS pixels.</summary>
    public const double MinFontSizePx = 12;

    /// <summary>Tags that are tap targets.</summary>
    private static readonly HashSet<string> TapTargetTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "button", "input", "select", "textarea",
    };

    [GeneratedRegex(@"(?<num>\d+(?:\.\d+)?)\s*px", RegexOptions.CultureInvariant)]
    private static partial Regex PxValueRegex();

    [GeneratedRegex(@"font-size\s*:\s*(?<num>\d+(?:\.\d+)?)\s*px", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex FontSizeRegex();

    /// <summary>Evaluates the mobile-friendliness rules over the page.</summary>
    public static void Evaluate(AccessibilityRuleContext context)
    {
        EvaluateViewport(context);
        EvaluateResponsiveSignals(context);
        EvaluateFontSizes(context);

        if (context.RenderedTreeAvailable)
        {
            EvaluateTapTargets(context);
            EvaluateContentFit(context);
        }
    }

    private static void EvaluateViewport(AccessibilityRuleContext context)
    {
        var viewport = context.Elements.FirstOrDefault(entry =>
            string.Equals(entry.Node.TagName, "meta", StringComparison.OrdinalIgnoreCase)
            && string.Equals(
                DomTraversal.Attr(entry.Node, "name")?.Trim(),
                "viewport",
                StringComparison.OrdinalIgnoreCase));

        if (viewport.Node is null)
        {
            context.AddDocument(
                AccessibilityRuleKeys.MobileViewport,
                "The page has no viewport meta tag; mobile browsers fall back to a desktop-width layout viewport.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["reason"] = "no viewport meta tag",
                });
            return;
        }

        var content = DomTraversal.Attr(viewport.Node, "content") ?? string.Empty;
        var directives = ParseViewportContent(content);
        var problems = new List<string>();
        if (!directives.TryGetValue("width", out var width)
            || !string.Equals(width.Trim(), "device-width", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add("width must be device-width");
        }

        if (directives.TryGetValue("initial-scale", out var scale)
            && (!double.TryParse(scale, NumberStyles.Float, CultureInfo.InvariantCulture, out var scaleValue) || scaleValue <= 0))
        {
            problems.Add("initial-scale must be a positive number");
        }

        if (directives.TryGetValue("user-scalable", out var scalable)
            && (string.Equals(scalable.Trim(), "no", StringComparison.OrdinalIgnoreCase) || scalable.Trim() == "0"))
        {
            problems.Add("user-scalable=no prevents pinch zoom");
        }

        if (directives.TryGetValue("maximum-scale", out var maxScale)
            && double.TryParse(maxScale, NumberStyles.Float, CultureInfo.InvariantCulture, out var maxScaleValue)
            && maxScaleValue < 2)
        {
            problems.Add("maximum-scale below 2 restricts pinch zoom");
        }

        if (problems.Count > 0)
        {
            context.Add(
                AccessibilityRuleKeys.MobileViewport,
                viewport.Node,
                viewport.Locator,
                "The viewport meta tag does not provide a device-width, zoomable mobile viewport.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["content"] = content,
                    ["problems"] = string.Join("; ", problems),
                });
        }
    }

    private static void EvaluateResponsiveSignals(AccessibilityRuleContext context)
    {
        foreach (var (node, _) in context.Elements)
        {
            var tag = node.TagName.ToLowerInvariant();
            if (tag == "style" && node.TextContent.Contains("@media", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            if (tag == "link" && DomTraversal.HasAttr(node, "media"))
            {
                return;
            }

            if (tag == "picture" || DomTraversal.HasAttr(node, "srcset") || DomTraversal.HasAttr(node, "sizes"))
            {
                return;
            }
        }

        context.AddDocument(
            AccessibilityRuleKeys.MobileResponsive,
            "No responsive-design signal was found (no media query, responsive image, or linked media attribute).",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["reason"] = "no media queries, srcset/sizes, or picture elements found in the document",
            });
    }

    private static void EvaluateFontSizes(AccessibilityRuleContext context)
    {
        var offenders = new List<double>();
        foreach (var (node, _) in context.Elements)
        {
            var inline = DomTraversal.Attr(node, "style");
            if (!string.IsNullOrWhiteSpace(inline))
            {
                AddIfSmall(inline, offenders);
            }

            if (string.Equals(node.TagName, "style", StringComparison.OrdinalIgnoreCase))
            {
                AddIfSmall(node.TextContent, offenders);
            }
        }

        if (offenders.Count == 0)
        {
            return;
        }

        context.AddDocument(
            AccessibilityRuleKeys.MobileFont,
            $"Declared font sizes below {MinFontSizePx.ToString("0", CultureInfo.InvariantCulture)} px are not legible on mobile.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["minimumPx"] = MinFontSizePx.ToString("0", CultureInfo.InvariantCulture),
                ["declaredSizesPx"] = string.Join(",", offenders.Distinct().OrderBy(value => value)
                    .Select(value => value.ToString("0.#", CultureInfo.InvariantCulture))),
                ["occurrences"] = offenders.Count.ToString(CultureInfo.InvariantCulture),
            });
    }

    private static void EvaluateTapTargets(AccessibilityRuleContext context)
    {
        var small = new List<string>();
        var close = new List<string>();
        foreach (var (node, _) in context.Elements)
        {
            if (!IsTapTarget(node) || small.Count >= 20)
            {
                continue;
            }

            var width = ReadDimension(node, "width");
            var height = ReadDimension(node, "height");
            if (width is not null && height is not null && (width < MinTapTargetSize || height < MinTapTargetSize))
            {
                small.Add($"{node.TagName} {width.Value:0.#}x{height.Value:0.#}px");
            }
        }

        foreach (var (node, _) in context.Elements)
        {
            var targets = node.Children.Where(IsTapTarget).ToList();
            for (var i = 1; i < targets.Count && close.Count < 20; i++)
            {
                var previousMargin = ReadMargin(targets[i - 1]);
                var nextMargin = ReadMargin(targets[i]);
                if (previousMargin is not null && nextMargin is not null
                    && previousMargin + nextMargin < MinTapTargetSpacing)
                {
                    close.Add($"{targets[i - 1].TagName}/{targets[i].TagName} {previousMargin + nextMargin:0.#}px");
                }
            }
        }

        if (small.Count > 0 || close.Count > 0)
        {
            var details = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["minimumPx"] = MinTapTargetSize.ToString(CultureInfo.InvariantCulture),
                ["minimumSpacingPx"] = MinTapTargetSpacing.ToString(CultureInfo.InvariantCulture),
            };
            if (small.Count > 0)
            {
                details["smallTargets"] = string.Join(",", small);
            }

            if (close.Count > 0)
            {
                details["closePairs"] = string.Join(",", close);
            }

            context.AddDocument(
                AccessibilityRuleKeys.MobileTapTarget,
                "One or more tap targets are smaller than the recommended minimum or too close together.",
                details);
        }
    }

    private static void EvaluateContentFit(AccessibilityRuleContext context)
    {
        var offenders = new List<string>();
        foreach (var (node, _) in context.Elements)
        {
            var width = ReadDimension(node, "width");
            if (width is not null && width > DefaultViewportWidth && offenders.Count < 20)
            {
                offenders.Add($"{node.TagName} {width.Value:0.#}px");
            }
        }

        if (offenders.Count == 0)
        {
            return;
        }

        context.AddDocument(
            AccessibilityRuleKeys.MobileContentFit,
            $"One or more elements are wider than the {DefaultViewportWidth} px mobile viewport.",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["viewportWidthPx"] = DefaultViewportWidth.ToString(CultureInfo.InvariantCulture),
                ["elements"] = string.Join(",", offenders),
            });
    }

    private static bool IsTapTarget(DomNode node) =>
        TapTargetTags.Contains(node.TagName)
        || (DomTraversal.Attr(node, "role") is { } role
            && string.Equals(role.Trim(), "button", StringComparison.OrdinalIgnoreCase));

    private static double? ReadDimension(DomNode node, string name)
    {
        if (DomTraversal.Attr(node, name) is { } attribute
            && double.TryParse(attribute, NumberStyles.Float, CultureInfo.InvariantCulture, out var attributeValue)
            && attributeValue >= 0)
        {
            return attributeValue;
        }

        var style = DomTraversal.Attr(node, "style");
        if (style is not null)
        {
            var match = Regex.Match(
                style,
                $@"(?:^|;)\s*{name}\s*:\s*(?<num>\d+(?:\.\d+)?)\s*px",
                RegexOptions.IgnoreCase,
                TimeSpan.FromMilliseconds(100));
            if (match.Success
                && double.TryParse(match.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var styleValue))
            {
                return styleValue;
            }
        }

        return null;
    }

    private static double? ReadMargin(DomNode node)
    {
        var style = DomTraversal.Attr(node, "style");
        if (style is null)
        {
            return null;
        }

        var match = Regex.Match(
            style,
            @"(?:^|;)\s*margin(?:-(?:left|right|top|bottom))?\s*:\s*(?<num>\d+(?:\.\d+)?)\s*px",
            RegexOptions.IgnoreCase,
            TimeSpan.FromMilliseconds(100));
        return match.Success
            && double.TryParse(match.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
    }

    private static void AddIfSmall(string declarations, List<double> offenders)
    {
        foreach (Match match in FontSizeRegex().Matches(declarations))
        {
            if (double.TryParse(match.Groups["num"].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var size)
                && size < MinFontSizePx)
            {
                offenders.Add(size);
            }
        }
    }

    private static Dictionary<string, string> ParseViewportContent(string content)
    {
        var directives = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in content.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var separator = part.IndexOf('=');
            if (separator > 0)
            {
                directives[part[..separator].Trim()] = part[(separator + 1)..].Trim();
            }
        }

        return directives;
    }
}
