using CrawlForge.Contracts.Audit;

namespace CrawlForge.Audit.Accessibility.Rules;

/// <summary>
/// Accessible-names family (FS-CRAWL-001 §7.10; CAP-D1-107): interactive
/// elements outside the form-label and link-purpose coverage — native buttons
/// and elements carrying an interactive WAI-ARIA role — must expose an
/// accessible name. Form controls are covered by <see cref="FormLabelRule"/>
/// and hyperlinks by <see cref="LinkPurposeRule"/>; this rule closes the gap
/// for buttons and interactive roles so a violation is reported once.
/// </summary>
internal static class AccessibleNameRule
{
    /// <summary>Interactive WAI-ARIA roles that require an accessible name.</summary>
    private static readonly HashSet<string> InteractiveRoles = new(StringComparer.Ordinal)
    {
        "button", "link", "checkbox", "radio", "switch", "tab", "menuitem",
        "menuitemcheckbox", "menuitemradio", "option", "treeitem",
    };

    /// <summary>Evaluates the accessible-name rule over the page.</summary>
    public static void Evaluate(AccessibilityRuleContext context)
    {
        foreach (var (node, locator) in context.Elements)
        {
            var tag = node.TagName.ToLowerInvariant();
            var isNativeButton = tag == "button";
            var role = DomTraversal.Attr(node, "role");
            var isInteractiveRole = false;
            if (!string.IsNullOrWhiteSpace(role))
            {
                foreach (var token in role.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                {
                    if (InteractiveRoles.Contains(token))
                    {
                        isInteractiveRole = true;
                        break;
                    }
                }
            }

            if (!isNativeButton && !isInteractiveRole)
            {
                continue;
            }

            // Submit/reset buttons take their name from the value attribute.
            if (isNativeButton)
            {
                var type = (DomTraversal.Attr(node, "type") ?? "submit").ToLowerInvariant();
                if (type is "submit" or "reset"
                    && !string.IsNullOrWhiteSpace(DomTraversal.Attr(node, "value")))
                {
                    continue;
                }
            }

            if (context.AccessibleName(node) is not null)
            {
                continue;
            }

            context.Add(
                AccessibilityRuleKeys.AccessibleName,
                node,
                locator,
                isNativeButton
                    ? "Button has no accessible name."
                    : $"Element with role '{role}' has no accessible name.",
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["element"] = tag,
                    ["role"] = role ?? string.Empty,
                });
        }
    }
}
