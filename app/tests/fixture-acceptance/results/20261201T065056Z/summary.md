# Fixture acceptance run — 20261201T065056Z (WP-08-04 harness v1.0.0)

- Fixture: http://127.0.0.1:47311
- Product git HEAD: fc3dc2115802fed083d50dce8091287703fe07ce
- Expected-results SHA-256: 9068684d683e7f4dcedabef4223d35ed69421e49ed4af591e353288a2d780211
- Exit code: 1 (2 selected trap verdict(s) FAIL: js:hash-route, js:live-websocket)
- Environment: CDP port notes=[]; fixture started_by_harness=True, reused=False. Pre-run session events: results/ENVIRONMENT-NOTES.md.

## Acceptance trap matrix (probe-2 convention: bulk runs pooled per mode)

| Mode | pass | partial | fail | not_testable |
|---|---:|---:|---:|---:|
| js | 7 | 1 | 2 | 1 |

### Mode js

| Trap | Result | Evidence |
|---|---|---|
| soft-404-client-route | pass | audit 52: client-rendered 'Page not found' classified soft-404 (indexability.soft-404[warning] indexability soft 404). |
| hash-route | fail | audit 52: no /hash-app/#/... view states discovered (rows under /hash-app/: 1). |
| client-side-redirect | pass | audit 52: JS redirect target reached and reported (redirect.client-side[warning] Client-side redirect: script navigated to http://127.0.0.1:47311/favicon.ico (script-navigation) after ~35 ms;; redirect.client-side[warning] Client-side redirect: script navigated to http://127.0.0.1:47311/pages/js-redirect-target.html (script-navigat). |
| postback-links | pass | audit 52: postback links reported as uncrawlable navigation (navigation.postback[warning] Uncrawlable postback navigation: 2 postback control(s) (__doPostBack / WebForm_DoPostBackWithOptions) perform ; navigation.postback[warning] Uncrawlable postback navigation: 2 postback control(s) (__doPostBack / WebForm_DoPostBackWithOptions) perform ). |
| cookieless-session | pass | audit 52: session segment stripped and reported (canonicalization.session-segment-removed[notice] Cookieless session segment removed during URL normalization; the canonical URL is stored without the session i; canonicalization.session-segment-removed[notice] Cookieless session segment removed during URL normalization; the canonical URL is stored without the session i). |
| large-viewstate | pass | audit 52: ViewState size flagged (performance.viewstate-weight[warning] ViewState weight: __VIEWSTATE + __EVENTVALIDATION total 114000 bytes exceeds the 102400-byte threshold; large ; performance.viewstate-weight[warning] ViewState weight: __VIEWSTATE + __EVENTVALIDATION total 114000 bytes exceeds the 102400-byte threshold; large ). |
| consent-banner | pass | audit 52: 1 tag hit(s) fired before consent and are reported (redirect.client-side[warning] Client-side redirect: script navigated to http://127.0.0.1:47311/collect?ev=page_view&consent=none (script-nav; analytics.consent-mode-missing[warning] Analytics tags fired without any default consent declaration (1 hit(s) observed).). |
| service-worker | pass | audit 52: service worker detected/reported (render.service-worker-registered[notice] render service worker registered; render.service-worker-registered[notice] render service worker registered). |
| live-websocket | fail | audit 52: /live/odds.html crawled=True but no never-quiet/websocket detection. |
| click-only-navigation | partial | audit 52: some click-only views discovered (['/spa/markets']) but no click/non-crawlable classification. |
| never-place-bet | not_testable | click discovery produced no exercised navigation (click-zone link rows=0; click-only /spa/promotions\|/spa/results URLs=0); nonGet==[] is vacuous, not an exercised click-safety pass. |

## Runs (normal entry points)

- **js-ui** mode=js entry=UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll project=39 config=43 audit=52 state=completed urls=138 findings=1037 duration=136.7s limits={"maxUrls": 220, "maxDepth": 6, "maxDurationSeconds": 180, "maxResponseBytes": null}
  - rendering inertness: rendering.enabled=True; 'no rendered tree is available' findings=0; /pages/js-only-target.html present=True; /pages/js-content.html totalWordCount=None
  - safety: nonGet == [] after audit

## Global assertions

- no-non-get-requests: ok=True
  - audit 52 (UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll): nonGet=[] ok=True
