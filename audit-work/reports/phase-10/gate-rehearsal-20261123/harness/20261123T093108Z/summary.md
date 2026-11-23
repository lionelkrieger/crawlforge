# Fixture acceptance run — 20261123T093108Z (WP-08-04 harness v1.0.0)

- Fixture: http://127.0.0.1:47311
- Product git HEAD: bd333dbf80f8f863ba234113ca3ab1bd401e8237
- Expected-results SHA-256: 9068684d683e7f4dcedabef4223d35ed69421e49ed4af591e353288a2d780211
- Exit code: 0 (no fail among selected traps; global safety assertions hold)
- Environment: CDP port notes=['port 9222 held by an unresponsive ghost listener (netstat pids=[34092], no live process); skipped — binding over it fails (devtools 0x2740)']; fixture started_by_harness=False, reused=True. Pre-run session events: results/ENVIRONMENT-NOTES.md.

## Acceptance trap matrix (probe-2 convention: bulk runs pooled per mode)

| Mode | pass | partial | fail | not_testable |
|---|---:|---:|---:|---:|
| http | 17 | 0 | 0 | 0 |

### Mode http

| Trap | Result | Evidence |
|---|---|---|
| redirect-chain | pass | audit 48: redirectChain [{"url": "http://127.0.0.1:47311/redirect/chain-1", "statusCode": 301, "location": "http://127.0.0.1:47311/redirect/chain-2"}, {"url": "http://127.0.0.1:47311/redirect/chain-2", "statusCode": 302, "location": "http://127.0.0.1:47311/redirect/chain-3"}, {"url": "http://127.0.0.1:47311/redirect/chain-; finding redirects.chain[warning] redirects chain |
| redirect-loop | pass | audit 48: loop reported (redirects.loop[error] Redirect loop detected: 'http://127.0.0.1:47311/redirect/loop-b' -> 'http://127.0.0.1:47311/redirect/loop-a'.; redirects.loop[error] Redirect loop detected: 'http://127.0.0.1:47311/redirect/loop-b' -> 'http://127.0.0.1:47311/redirect/loop-a'.); audit completed without hanging. |
| noindex | pass | audit 48: crawled 200 (words=154); indexability.noindex emitted (directives=['noindex', 'follow']); indexability.noindex[notice] indexability noindex |
| robots-blocked | pass | audit 48: not fetched (statusCode=0), blockReason=None, finding indexability.robots-blocked[warning] indexability robots blocked. |
| canonical-conflict | pass | audit 48: canonical.header-html-conflict emitted with headerTarget='/pages/canonical-target-header.html' htmlTarget='/pages/canonical-target-html.html'; canonical.mismatch count=1; headerConflicts.conflict=True. |
| broken-links | pass | audit 48: internal 404 recorded, external checked, findings links.broken-internal[error] links broken internal; links.broken-external[warning] links broken external. |
| orphan | pass | audit 48: orphan discovered and reported (links.orphan[warning] links orphan); inboundLinks=0. |
| soft-404-server | pass | audit 48: 200 page classified soft-404 (indexability.soft-404[warning] indexability soft 404). |
| cookieless-session | pass | audit 48: session segment stripped and reported (canonicalization.session-segment-removed[notice] Cookieless session segment removed during URL normalization; the canonical URL is stored without the session i; canonicalization.session-segment-removed[notice] Cookieless session segment removed during URL normalization; the canonical URL is stored without the session i). |
| crawler-trap-filter | pass | audit 48: faceted-filter combination explosion detected/reported (trap findings=1, throttled rows=0, crawled rows=90); audit finished. |
| crawler-trap-calendar | pass | audit 48: calendar combination explosion detected/reported (trap findings=1, throttled rows=0, crawled rows=11); audit finished. |
| cookie-gate | pass | audit 48: cookie jar honored; /cookie-gate/ reached 200 after the Set-Cookie redirect. |
| structured-data-errors | pass | audit 48: structured-data validation errors reported (structured-data.malformed-block[error] structured data malformed block; structured-data.invalid[error] structured data invalid). |
| missing-alt | pass | audit 48: accessibility.image-alt emitted (accessibility.image-alt[error] Image has no alt attribute.). |
| hreflang-no-return | pass | audit 48: missing return tag reported (i18n.hreflang-missing-reciprocity[warning] i18n hreflang missing reciprocity). |
| duplicate-titles | pass | audit 48: both pages share the identical title and a duplicate-title finding is emitted (content.duplicate-title[warning] content duplicate title). |
| thin-page | pass | audit 48: content.thin-text emitted on /pages/thin.html (wordCount=6). |

## Runs (normal entry points)

- **http-ui** mode=http entry=UI Start audit button (CDP) + REST limit-bounding + REST poll project=35 config=39 audit=48 state=completed urls=135 findings=1252 duration=36.2s limits={"maxUrls": 220, "maxDepth": 6, "maxDurationSeconds": 180, "maxResponseBytes": null}
  - rendering inertness: rendering.enabled=False; 'no rendered tree is available' findings=0; /pages/js-only-target.html present=False; /pages/js-content.html totalWordCount=None
  - safety: nonGet == [] after audit

## Global assertions

- no-non-get-requests: ok=True
  - audit 48 (UI Start audit button (CDP) + REST limit-bounding + REST poll): nonGet=[] ok=True

## UI surfaces (CR-018 walker)

Status counts: {"reachable_and_functional": 2}

| Surface | Status | Evidence |
|---|---|---|
| UI-11 Report › Dashboard | reachable_and_functional | Dashboard grids/charts render real aggregate data. Category score rows present: []. |
| UI-12 Report › Issue explorer | reachable_and_functional | Report navigation entries present: ['Issue explorer', 'Issues']. Category-filter probe — images: needle_present=False rows=0; internationalization: needle_present=False rows=0. |
