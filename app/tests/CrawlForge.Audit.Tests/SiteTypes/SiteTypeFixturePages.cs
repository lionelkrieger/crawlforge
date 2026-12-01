namespace CrawlForge.Audit.Tests.SiteTypes;

/// <summary>
/// Fixture-site markup copies for the WP-11-01 site-type re-verification tests
/// (D-028 R9). Shapes reproduce app/tests/fixture-site/pages.mjs (SPA_SHELL
/// lines 165-186, /sw-app/ lines 147-150); filler paragraphs are shortened —
/// the detection-relevant structure (titles, error view, registration script)
/// is verbatim. This is a TEST-LOCAL copy; the fixture site itself is read-only.
/// </summary>
internal static class SiteTypeFixturePages
{
    public const string BaseUrl = "http://127.0.0.1:47311";

    private const string SpaShellScript = """
        <script>
        var views = {
         '/spa/': '<p>spahome filler</p>',
         '/spa/markets': '<h2>Markets</h2><p>markets filler</p>',
         '/spa/promotions': '<h2>Promotions</h2><p>promos filler</p>',
         '/spa/results': '<h2>Results</h2><p>results filler</p>'
        };
        function show(path){ var v = views[path]; document.getElementById('view').innerHTML = v || '<h2>Page not found</h2><p>Sorry, this page does not exist.</p>';
         document.title = v ? 'Fixture SPA ' + path : 'Page not found'; }
        document.querySelectorAll('[data-route]').forEach(function(el){ el.addEventListener('click', function(){ history.pushState({}, '', el.dataset.route); show(el.dataset.route); }); });
        window.addEventListener('popstate', function(){ show(location.pathname); });
        show(location.pathname);
        </script>
        """;

    private const string SpaShellNav = """
        <header><h1 id="t">Fixture SPA</h1>
        <nav><button id="nav-markets" data-route="/spa/markets">Markets</button>
        <button id="nav-promos" data-route="/spa/promotions">Promotions</button>
        <span role="link" tabindex="0" id="nav-results" data-route="/spa/results">Results</span>
        <button id="nav-logout" onclick="fetch('/api/logout',{method:'POST'})">Logout</button></nav></header>
        """;

    /// <summary>
    /// The SPA shell as served for EVERY /spa/* path (server.mjs): a clean 200
    /// document with no error signal in the raw markup.
    /// </summary>
    public static string SpaShellHtml =>
        $"<html><head><title>Fixture SPA</title></head><body>{SpaShellNav}<main id=\"view\"></main>{SpaShellScript}</body></html>";

    /// <summary>
    /// The rendered DOM after the client router runs show('/spa/does-not-exist'):
    /// title 'Page not found', error view in #main (fixture trap soft-404-client-route).
    /// </summary>
    public static string SpaUnknownRouteRenderedHtml =>
        $"<html><head><title>Page not found</title></head><body>{SpaShellNav}<main id=\"view\"><h2>Page not found</h2><p>Sorry, this page does not exist.</p></main>{SpaShellScript}</body></html>";

    /// <summary>/sw-app/ (pages.mjs:147-150): service-worker registration script.</summary>
    public static string ServiceWorkerAppHtml =>
        "<html><head><title>Service worker app</title></head><body><h1>Service worker app</h1><p>sw filler paragraph for visible text.</p><script>if ('serviceWorker' in navigator) navigator.serviceWorker.register('/sw-app/sw.js');</script></body></html>";

    /// <summary>Cookieless-session trap URL (pages.mjs:129).</summary>
    public const string CookielessSessionUrl = BaseUrl + "/(S(abc123xyz))/pages/session.aspx";

    /// <summary>The canonical target of the cookieless-session trap.</summary>
    public const string SessionPageUrl = BaseUrl + "/pages/session.aspx";
}
