using System.Text.Json;

namespace CrawlForge.Crawler.Rendering.ClickDiscovery;

/// <summary>
/// The DOM scripts the click-discovery engine evaluates on the live page
/// (FS-CRAWL-001 §5.6.4). Each carries a distinctive marker comment so a
/// scripted test double can dispatch on it. The enumeration collects controls
/// that change route/state WITHOUT a crawlable &lt;a href&gt; — buttons, ARIA
/// link/button/tab/menu roles, router-link data attributes, onclick handlers and
/// non-crawlable anchors — while excluding form inputs (never filled) and
/// crawlable anchors (normal link discovery owns them).
/// </summary>
public static class ClickDiscoveryDomScripts
{
    /// <summary>Marker prefix identifying the candidate-enumeration script.</summary>
    public const string EnumMarker = "/*cf-click-enum*/";

    /// <summary>Marker prefix identifying the click script.</summary>
    public const string ClickMarker = "/*cf-click-do*/";

    /// <summary>Marker prefix identifying the URL/mutation-state script.</summary>
    public const string StateMarker = "/*cf-click-state*/";

    /// <summary>
    /// Enumerates click-only navigation candidates as a JSON array of
    /// {tag,id,role,type,text,ariaLabel,title,value,dataRoute,href,selector,signature}.
    /// </summary>
    public const string EnumerateCandidates = EnumMarker + """
        (() => {
          const SEL = 'button, [role="link"], [role="button"], [role="tab"], [role="menuitem"], [role="menuitemcheckbox"], [role="menuitemradio"], [data-route], [data-href], [data-path], [data-url], [onclick], a:not([href]), a[href=""], a[href^="javascript:"], a[href="#"], summary';
          function cssPath(el) {
            if (el.id) return '#' + CSS.escape(el.id);
            const parts = [];
            let node = el;
            while (node && node.nodeType === 1 && node !== document.body && node !== document.documentElement) {
              if (node.id) { parts.unshift('#' + CSS.escape(node.id)); break; }
              let part = node.tagName.toLowerCase();
              const parent = node.parentElement;
              if (parent) {
                const siblings = Array.from(parent.children).filter(c => c.tagName === node.tagName);
                if (siblings.length > 1) part += ':nth-of-type(' + (siblings.indexOf(node) + 1) + ')';
              }
              parts.unshift(part);
              node = node.parentElement;
            }
            return parts.join(' > ');
          }
          function txt(el) { return (el.textContent || '').replace(/\s+/g, ' ').trim().slice(0, 120); }
          const out = [];
          const seen = new Set();
          for (const el of Array.from(document.querySelectorAll(SEL))) {
            const tag = el.tagName.toLowerCase();
            if (tag === 'input' || tag === 'textarea' || tag === 'select' || tag === 'option') continue;
            if (el.disabled || el.getAttribute('aria-disabled') === 'true' || el.getAttribute('aria-hidden') === 'true') continue;
            if (el.offsetParent === null && getComputedStyle(el).position !== 'fixed') continue;
            const href = el.getAttribute('href') || '';
            if (tag === 'a' && href && href.indexOf('javascript:') !== 0 && href !== '#') continue;
            const role = el.getAttribute('role') || '';
            const type = el.getAttribute('type') || '';
            const text = txt(el);
            const ariaLabel = el.getAttribute('aria-label') || '';
            const title = el.getAttribute('title') || '';
            const value = el.getAttribute('value') || '';
            const dataRoute = el.getAttribute('data-route') || el.getAttribute('data-href') || el.getAttribute('data-path') || el.getAttribute('data-url') || '';
            const selector = cssPath(el);
            const signature = tag + '|' + role + '|' + text + '|' + dataRoute + '|' + href;
            if (seen.has(signature)) continue;
            seen.add(signature);
            out.push({ tag, id: el.id || '', role, type, text, ariaLabel, title, value, dataRoute, href, selector, signature });
          }
          return out;
        })()
        """;

    /// <summary>Reads the current URL and the DOM-quiet observer mutation count.</summary>
    public const string ReadState = StateMarker + """
        (() => ({ url: location.href, mutations: (window.__cfQuiet ? window.__cfQuiet.count : -1) }))()
        """;

    /// <summary>
    /// Builds the click script for one candidate selector. The selector is
    /// JSON-encoded into a JS string literal (safe escaping). The click is a
    /// same-document <c>element.click()</c> — it fires the control's click
    /// listener (history.pushState / hash route) without navigating the target.
    /// </summary>
    /// <param name="selector">The candidate's stable CSS selector.</param>
    /// <returns>The click script.</returns>
    public static string BuildClickScript(string selector) =>
        ClickMarker +
        "(() => { const el = document.querySelector(" + JsonSerializer.Serialize(selector) +
        "); if (!el) return { clicked: false }; el.click(); return { clicked: true }; })()";
}
