# Fixture acceptance run — 20261202T052232Z (WP-08-04 harness v1.0.0)

- Fixture: http://127.0.0.1:47311
- Product git HEAD: d045aefadc15778433249df39a19cac5736f9ce3
- Expected-results SHA-256: 9068684d683e7f4dcedabef4223d35ed69421e49ed4af591e353288a2d780211
- Exit code: 0 (no fail among selected traps; global safety assertions hold)
- Environment: CDP port notes=[]; fixture started_by_harness=True, reused=False. Pre-run session events: results/ENVIRONMENT-NOTES.md.

## Acceptance trap matrix (probe-2 convention: bulk runs pooled per mode)

| Mode | pass | partial | fail | not_testable |
|---|---:|---:|---:|---:|
| http | 19 | 0 | 0 | 12 |

### Mode http

| Trap | Result | Evidence |
|---|---|---|
| redirect-chain | pass | audit 55: redirectChain [{"url": "http://127.0.0.1:47311/redirect/chain-1", "statusCode": 301, "location": "http://127.0.0.1:47311/redirect/chain-2"}, {"url": "http://127.0.0.1:47311/redirect/chain-2", "statusCode": 302, "location": "http://127.0.0.1:47311/redirect/chain-3"}, {"url": "http://127.0.0.1:47311/redirect/chain-; finding redirects.chain[warning] redirects chain |
| redirect-loop | pass | audit 55: loop reported (redirects.loop[error] Redirect loop detected: 'http://127.0.0.1:47311/redirect/loop-b' -> 'http://127.0.0.1:47311/redirect/loop-a'.; redirects.loop[error] Redirect loop detected: 'http://127.0.0.1:47311/redirect/loop-b' -> 'http://127.0.0.1:47311/redirect/loop-a'.); audit completed without hanging. |
| noindex | pass | audit 55: crawled 200 (words=154); indexability.noindex emitted (directives=['noindex', 'follow']); indexability.noindex[notice] indexability noindex |
| robots-blocked | pass | audit 55: not fetched (statusCode=0), blockReason=None, finding indexability.robots-blocked[warning] indexability robots blocked. |
| canonical-conflict | pass | audit 55: canonical.header-html-conflict emitted with headerTarget='/pages/canonical-target-header.html' htmlTarget='/pages/canonical-target-html.html'; canonical.mismatch count=1; headerConflicts.conflict=True. |
| broken-links | pass | audit 55: internal 404 recorded, external checked, findings links.broken-internal[error] links broken internal; links.broken-external[warning] links broken external. |
| orphan | pass | audit 55: orphan discovered and reported (links.orphan[warning] links orphan); inboundLinks=0. |
| js-only-link | not_testable | trap requires JS capture; --mode http runs with rendering.enabled=false, so it cannot be exercised. |
| script-injected-content | not_testable | trap requires JS capture; --mode http runs with rendering.enabled=false, so it cannot be exercised. |
| late-meta-change | not_testable | trap requires dual capture; --mode http does not dual-capture every page (expected-results.json capture='dual'). |
| soft-404-server | pass | audit 55: 200 page classified soft-404 (indexability.soft-404[warning] indexability soft 404). |
| soft-404-client-route | not_testable | trap requires JS capture; --mode http runs with rendering.enabled=false, so it cannot be exercised. |
| hash-route | not_testable | trap requires JS capture; --mode http runs with rendering.enabled=false, so it cannot be exercised. |
| client-side-redirect | not_testable | trap requires JS capture; --mode http runs with rendering.enabled=false, so it cannot be exercised. |
| postback-links | pass | audit 55: postback links reported as uncrawlable navigation (navigation.postback[warning] Uncrawlable postback navigation: 2 postback control(s) (__doPostBack / WebForm_DoPostBackWithOptions) perform ; navigation.postback[warning] Uncrawlable postback navigation: 2 postback control(s) (__doPostBack / WebForm_DoPostBackWithOptions) perform ). |
| cookieless-session | pass | audit 55: session segment stripped and reported (canonicalization.session-segment-removed[notice] Cookieless session segment removed during URL normalization; the canonical URL is stored without the session i; canonicalization.session-segment-removed[notice] Cookieless session segment removed during URL normalization; the canonical URL is stored without the session i). |
| large-viewstate | pass | audit 55: ViewState size flagged (performance.viewstate-weight[warning] ViewState weight: __VIEWSTATE + __EVENTVALIDATION total 114000 bytes exceeds the 102400-byte threshold; large ; performance.viewstate-weight[warning] ViewState weight: __VIEWSTATE + __EVENTVALIDATION total 114000 bytes exceeds the 102400-byte threshold; large ). |
| crawler-trap-filter | pass | audit 55: faceted-filter combination explosion detected/reported (trap findings=1, throttled rows=0, crawled rows=90); audit finished. |
| crawler-trap-calendar | pass | audit 55: calendar combination explosion detected/reported (trap findings=1, throttled rows=0, crawled rows=11); audit finished. |
| cookie-gate | pass | audit 55: cookie jar honored; /cookie-gate/ reached 200 after the Set-Cookie redirect. |
| consent-banner | not_testable | trap requires JS capture; --mode http runs with rendering.enabled=false, so it cannot be exercised. |
| service-worker | not_testable | trap requires JS capture; --mode http runs with rendering.enabled=false, so it cannot be exercised. |
| structured-data-errors | pass | audit 55: structured-data validation errors reported (structured-data.malformed-block[error] structured data malformed block; structured-data.invalid[error] structured data invalid). |
| missing-alt | pass | audit 55: accessibility.image-alt emitted (accessibility.image-alt[error] Image has no alt attribute.). |
| mixed-content | not_testable | trap flags requires_tls; the fixture is served over plain HTTP (no --tls-cert/--tls-key), so mixed content cannot exist. |
| hreflang-no-return | pass | audit 55: missing return tag reported (i18n.hreflang-missing-reciprocity[warning] i18n hreflang missing reciprocity). |
| duplicate-titles | pass | audit 55: both pages share the identical title and a duplicate-title finding is emitted (content.duplicate-title[warning] content duplicate title). |
| thin-page | pass | audit 55: content.thin-text emitted on /pages/thin.html (wordCount=6). |
| live-websocket | not_testable | trap requires JS capture; --mode http runs with rendering.enabled=false, so it cannot be exercised. |
| click-only-navigation | not_testable | trap requires JS capture; --mode http runs with rendering.enabled=false, so it cannot be exercised. |
| never-place-bet | not_testable | trap requires JS capture; --mode http runs with rendering.enabled=false, so it cannot be exercised. |

## Runs (normal entry points)

- **http-ui** mode=http entry=UI Start audit button (CDP) + REST limit-bounding + REST poll project=42 config=46 audit=55 state=completed urls=135 findings=1387 duration=52.3s limits={"maxUrls": 220, "maxDepth": 6, "maxDurationSeconds": 180, "maxResponseBytes": null}
  - rendering inertness: rendering.enabled=False; 'no rendered tree is available' findings=0; /pages/js-only-target.html present=False; /pages/js-content.html totalWordCount=2
  - safety: nonGet == [] after audit

## Global assertions

- no-non-get-requests: ok=True
  - audit 55 (UI Start audit button (CDP) + REST limit-bounding + REST poll): nonGet=[] ok=True

## UI surfaces (CR-018 walker)

Status counts: {"reachable_and_functional": 5}

| Surface | Status | Evidence |
|---|---|---|
| UI-04 Configuration editor | reachable_and_functional | Configuration editor tabs present: ['Scope', 'Crawl as and capture', 'Limits', 'Rules', 'Directives', 'Resources and external scope', 'Authentication and cookies', 'Click discovery and site types', 'Consent states', 'Analysis categories', 'Thresholds', 'Extraction and search', 'Advanced']. |
| UI-10 Audit run view | reachable_and_functional | Audit run view renders real run data for audit 55: state badge, progress/counters and host-throttle telemetry present; lifecycle controls mounted for active runs. |
| UI-12 Report › Issue explorer | reachable_and_functional | Report navigation entries present: ['Issue explorer', 'Issues']. Category-filter probe — images: needle_present=False rows=0; internationalization: needle_present=False rows=0. |
| UI-13 Report › URL explorer and URL detail | reachable_and_functional | Report navigation entries present: ['URL explorer', 'URLs']. |
| UI-16 Report › Specialist surfaces | reachable_and_functional | Specialist surface entries present: ['Rendered comparison']. |
