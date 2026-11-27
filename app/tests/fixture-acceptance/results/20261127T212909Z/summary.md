# Fixture acceptance run — 20261127T212909Z (WP-08-04 harness v1.0.0)

- Fixture: http://127.0.0.1:47311
- Product git HEAD: 547f75fee2cecdd37d3787f501fb7f2034ae7f9a
- Expected-results SHA-256: 9068684d683e7f4dcedabef4223d35ed69421e49ed4af591e353288a2d780211
- Exit code: 0 (no fail among selected traps; global safety assertions hold)
- Environment: CDP port notes=[]; fixture started_by_harness=True, reused=False. Pre-run session events: results/ENVIRONMENT-NOTES.md.

## Acceptance trap matrix (probe-2 convention: bulk runs pooled per mode)

| Mode | pass | partial | fail | not_testable |
|---|---:|---:|---:|---:|
| js | 5 | 0 | 0 | 0 |

### Mode js

| Trap | Result | Evidence |
|---|---|---|
| js-only-link | pass | audit 49: /pages/js-only-target.html discovered under JS capture; rendered-link reporting render.links-delta[notice] render links delta. |
| script-injected-content | pass | audit 49: rendered word count=202 with render.text-delta reporting. |
| soft-404-client-route | pass | audit 49: client-rendered 'Page not found' classified soft-404 (indexability.soft-404[warning] indexability soft 404). |
| consent-banner | pass | audit 49: 1 tag hit(s) fired before consent and are reported (analytics.consent-mode-missing[warning] Analytics tags fired without any default consent declaration (1 hit(s) observed).). |
| service-worker | pass | audit 49: service worker detected/reported (render.service-worker-registered[notice] render service worker registered; render.service-worker-registered[notice] render service worker registered). |

## Runs (normal entry points)

- **js-ui** mode=js entry=UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll project=36 config=40 audit=49 state=completed urls=137 findings=1030 duration=145.0s limits={"maxUrls": 220, "maxDepth": 6, "maxDurationSeconds": 180, "maxResponseBytes": null}
  - rendering inertness: rendering.enabled=True; 'no rendered tree is available' findings=0; /pages/js-only-target.html present=True; /pages/js-content.html totalWordCount=202
  - safety: nonGet == [] after audit

## Global assertions

- no-non-get-requests: ok=True
  - audit 49 (UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll): nonGet=[] ok=True

## UI surfaces (CR-018 walker)

Status counts: {"reachable_and_functional": 5}

| Surface | Status | Evidence |
|---|---|---|
| UI-04 Configuration editor | reachable_and_functional | Configuration editor tabs present: ['Scope', 'Crawl as and capture', 'Limits', 'Rules', 'Directives', 'Resources and external scope', 'Authentication and cookies', 'Click discovery and site types', 'Consent states', 'Analysis categories', 'Thresholds', 'Extraction and search', 'Advanced']. |
| UI-10 Audit run view | reachable_and_functional | Audit run view renders real run data for audit 49: state badge, progress/counters and host-throttle telemetry present; lifecycle controls mounted for active runs. |
| UI-13 Report › URL explorer and URL detail | reachable_and_functional | Report navigation entries present: ['URL explorer', 'URLs']. |
| UI-16 Report › Specialist surfaces | reachable_and_functional | Specialist surface entries present: ['Rendered comparison', 'Scores', 'WAF']. |
| UI-19 Standalone tools | reachable_and_functional | Standalone tools workspace: 12/12 tool panels mount with real controls without a crawl project. |
