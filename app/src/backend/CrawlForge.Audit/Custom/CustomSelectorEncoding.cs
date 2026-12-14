namespace CrawlForge.Audit.Custom;

/// <summary>
/// The selector codec for the custom extraction family (FS-CRAWL-001 §7.9,
/// CAP-G-156/157). The locked <see cref="Contracts.Audit.CustomExtractionRule.Selector"/>
/// string is opaque, so the source token and the capture-target suffix travel
/// inside it — the locked engine parser preserves the string verbatim and the
/// extractor decodes it. No contract member is required.
/// </summary>
/// <remarks>
/// Grammar (tokens are reserved; a plain CSS selector never starts with one):
/// <code>
/// selector := [ "raw:" | "rendered:" | "both:" ] [ "xpath:" | "regex:" ] body [ "::markup" | "::outer" | " @attribute" ]
/// </code>
/// <para>Examples: <c>.price</c> (baseline CSS text), <c>xpath://h1</c>,
/// <c>regex:&lt;title&gt;(.*)&lt;/title&gt;</c>, <c>rendered:.price</c>,
/// <c>both:xpath://h1</c>, <c>h1::outer</c>, <c>a @href</c>.</para>
/// </remarks>
public static class CustomSelectorEncoding
{
    private const string XPathPrefix = "xpath:";
    private const string RegexPrefix = "regex:";
    private const string MarkupSuffix = "::markup";
    private const string OuterSuffix = "::outer";

    /// <summary>
    /// Encodes a typed rule configuration into the canonical selector string.
    /// </summary>
    /// <param name="rule">Typed rule configuration.</param>
    /// <returns>The selector string carried by the locked rule record.</returns>
    public static string Encode(CustomExtractionRuleConfig rule)
    {
        ArgumentNullException.ThrowIfNull(rule);

        string prefix = rule.Source switch
        {
            CustomExtractionSource.Raw => "raw:",
            CustomExtractionSource.Rendered => "rendered:",
            CustomExtractionSource.Both => "both:",
            _ => string.Empty
        };

        string suffix = rule.Target switch
        {
            CustomExtractionTarget.InnerMarkup => MarkupSuffix,
            CustomExtractionTarget.OuterMarkup => OuterSuffix,
            CustomExtractionTarget.Attribute when !string.IsNullOrWhiteSpace(rule.AttributeName) => " @" + rule.AttributeName.Trim(),
            _ => string.Empty
        };

        return prefix + rule.Selector.Trim() + suffix;
    }

    /// <summary>
    /// Decodes a selector string into its source, capture target, attribute name
    /// and body. Unknown or malformed tokens degrade to the baseline (auto
    /// source, element text) — never throws.
    /// </summary>
    /// <param name="selector">Selector string (may be null).</param>
    /// <returns>The decoded parts; <paramref name="body"/> keeps method prefixes.</returns>
    public static (CustomExtractionSource Source, CustomExtractionTarget Target, string? AttributeName, string Body) Decode(string? selector)
    {
        string text = selector?.Trim() ?? string.Empty;
        if (text.Length == 0)
        {
            return (CustomExtractionSource.Auto, CustomExtractionTarget.Text, null, text);
        }

        CustomExtractionSource source = CustomExtractionSource.Auto;
        if (TryTakeSourceToken(text, out source, out text))
        {
            text = text.TrimStart();
        }

        bool isRegex = text.StartsWith(RegexPrefix, StringComparison.OrdinalIgnoreCase);
        if (isRegex)
        {
            // A regex pattern runs over markup; capture-target suffixes do not apply.
            return (source, CustomExtractionTarget.Text, null, text);
        }

        string body = text;
        CustomExtractionTarget target = CustomExtractionTarget.Text;
        string? attributeName = null;

        int markupIndex = body.LastIndexOf(MarkupSuffix, StringComparison.OrdinalIgnoreCase);
        int outerIndex = body.LastIndexOf(OuterSuffix, StringComparison.OrdinalIgnoreCase);
        int attributeIndex = body.LastIndexOf(" @", StringComparison.Ordinal);

        int cutoff = -1;
        if (markupIndex >= 0)
        {
            target = CustomExtractionTarget.InnerMarkup;
            cutoff = markupIndex;
        }

        if (outerIndex >= 0 && outerIndex > cutoff)
        {
            target = CustomExtractionTarget.OuterMarkup;
            cutoff = outerIndex;
        }

        if (attributeIndex >= 0 && attributeIndex > cutoff)
        {
            target = CustomExtractionTarget.Attribute;
            attributeName = body.Substring(attributeIndex + 2).Trim();
            cutoff = attributeIndex;
        }

        if (cutoff >= 0)
        {
            body = body.Substring(0, cutoff).Trim();
        }

        return (source, target, attributeName, body);
    }

    private static bool TryTakeSourceToken(string text, out CustomExtractionSource source, out string remainder)
    {
        source = CustomExtractionSource.Auto;

        foreach (var (token, value) in SourceTokens)
        {
            if (text.StartsWith(token, StringComparison.OrdinalIgnoreCase) &&
                text.Length > token.Length && text[token.Length] == ':')
            {
                source = value;
                remainder = text.Substring(token.Length + 1);
                return true;
            }
        }

        remainder = text;
        return false;
    }

    private static readonly (string Token, CustomExtractionSource Value)[] SourceTokens =
    {
        ("raw", CustomExtractionSource.Raw),
        ("rendered", CustomExtractionSource.Rendered),
        ("both", CustomExtractionSource.Both)
    };
}
