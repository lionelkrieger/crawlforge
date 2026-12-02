# Fixture acceptance run — 20261202T051745Z (WP-08-04 harness v1.0.0)

- Fixture: http://127.0.0.1:47311
- Product git HEAD: d045aefadc15778433249df39a19cac5736f9ce3
- Expected-results SHA-256: 9068684d683e7f4dcedabef4223d35ed69421e49ed4af591e353288a2d780211
- Exit code: 0 (no fail among selected traps; global safety assertions hold)
- Environment: CDP port notes=[]; fixture started_by_harness=True, reused=False. Pre-run session events: results/ENVIRONMENT-NOTES.md.

## Acceptance trap matrix (probe-2 convention: bulk runs pooled per mode)

| Mode | pass | partial | fail | not_testable |
|---|---:|---:|---:|---:|
| js | 11 | 0 | 0 | 0 |

### Mode js

| Trap | Result | Evidence |
|---|---|---|
| soft-404-client-route | pass | audit 54: client-rendered 'Page not found' classified soft-404 (indexability.soft-404[warning] indexability soft 404). |
| hash-route | pass | audit 54: hash views captured as distinct states (2); findings spa.hash-route[warning] Hash routing detected: 2 distinct hash route(s) (#/ or #!) are not indexed by search engines; hash-route mode ; spa.hash-route[warning] Hash routing detected: 2 distinct hash route(s) (#/ or #!) are not indexed by search engines; hash-route mode . |
| client-side-redirect | pass | audit 54: JS redirect target reached and reported (redirect.client-side[warning] Client-side redirect: script navigated to http://127.0.0.1:47311/favicon.ico (script-navigation) after ~36 ms;; redirect.client-side[warning] Client-side redirect: script navigated to http://127.0.0.1:47311/pages/js-redirect-target.html (script-navigat). |
| postback-links | pass | audit 54: postback links reported as uncrawlable navigation (navigation.postback[warning] Uncrawlable postback navigation: 2 postback control(s) (__doPostBack / WebForm_DoPostBackWithOptions) perform ; navigation.postback[warning] Uncrawlable postback navigation: 2 postback control(s) (__doPostBack / WebForm_DoPostBackWithOptions) perform ). |
| cookieless-session | pass | audit 54: session segment stripped and reported (canonicalization.session-segment-removed[notice] Cookieless session segment removed during URL normalization; the canonical URL is stored without the session i; canonicalization.session-segment-removed[notice] Cookieless session segment removed during URL normalization; the canonical URL is stored without the session i). |
| large-viewstate | pass | audit 54: ViewState size flagged (performance.viewstate-weight[warning] ViewState weight: __VIEWSTATE + __EVENTVALIDATION total 114000 bytes exceeds the 102400-byte threshold; large ; performance.viewstate-weight[warning] ViewState weight: __VIEWSTATE + __EVENTVALIDATION total 114000 bytes exceeds the 102400-byte threshold; large ). |
| consent-banner | pass | audit 54: 1 tag hit(s) fired before consent and are reported (redirect.client-side[warning] Client-side redirect: script navigated to http://127.0.0.1:47311/collect?ev=page_view&consent=none (script-nav; analytics.consent-mode-missing[warning] Analytics tags fired without any default consent declaration (1 hit(s) observed).). |
| service-worker | pass | audit 54: service worker detected/reported (render.service-worker-registered[notice] render service worker registered; render.service-worker-registered[notice] render service worker registered). |
| live-websocket | pass | audit 54: /live/odds.html rendered with the live feed proven from stored evidence — 1 websocket/streaming waterfall entry (statuses ['101']) and the feed replaced the 'Connecting...' placeholder with 'Home 2.71 - 2.43 Away' in the stored renderedDom artifact; settling within the wait rule without the 20 s cap is proven by the real-wire session test LiveOdds_StreamingOnlyActivity_SettlesWithoutCap  |
| click-only-navigation | pass | audit 54: click-only views discovered (['/spa/markets', '/spa/promotions', '/spa/results']) and classified (navigation.postback[warning] Uncrawlable postback navigation: 2 postback control(s) (__doPostBack / WebForm_DoPostBackWithOptions) perform ). |
| never-place-bet | pass | audit 54: click discovery exercised and nonGet == [] — no betting/deposit/logout control triggered. |

## Runs (normal entry points)

- **js-ui** mode=js entry=UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll project=41 config=45 audit=54 state=completed urls=142 findings=1074 duration=165.0s limits={"maxUrls": 220, "maxDepth": 6, "maxDurationSeconds": 180, "maxResponseBytes": null}
  - rendering inertness: rendering.enabled=True; 'no rendered tree is available' findings=0; /pages/js-only-target.html present=True; /pages/js-content.html totalWordCount=None
  - safety: nonGet == [] after audit

## Global assertions

- no-non-get-requests: ok=True
  - audit 54 (UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll): nonGet=[] ok=True
