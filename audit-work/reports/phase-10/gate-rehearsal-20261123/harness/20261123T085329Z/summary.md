# Fixture acceptance run — 20261123T085329Z (WP-08-04 harness v1.0.0)

- Fixture: http://127.0.0.1:47311
- Product git HEAD: bd333dbf80f8f863ba234113ca3ab1bd401e8237
- Expected-results SHA-256: 9068684d683e7f4dcedabef4223d35ed69421e49ed4af591e353288a2d780211
- Exit code: 0 (no fail among selected traps; global safety assertions hold)
- Environment: CDP port notes=[]; fixture started_by_harness=False, reused=True. Pre-run session events: results/ENVIRONMENT-NOTES.md.

## Acceptance trap matrix (probe-2 convention: bulk runs pooled per mode)

| Mode | pass | partial | fail | not_testable |
|---|---:|---:|---:|---:|
| js | 4 | 1 | 0 | 0 |

### Mode js

| Trap | Result | Evidence |
|---|---|---|
| js-only-link | pass | audit 44: /pages/js-only-target.html discovered under JS capture; rendered-link reporting render.links-delta[notice] render links delta. |
| script-injected-content | pass | audit 44: rendered word count=202 with render.text-delta reporting. |
| soft-404-client-route | pass | audit 44: client-rendered 'Page not found' classified soft-404 (indexability.soft-404[warning] indexability soft 404). |
| consent-banner | partial | audit 44: 1 pre-consent tag hit(s) recorded by the fixture but no consent-violation finding. |
| service-worker | pass | audit 44: service worker detected/reported (render.service-worker-registered[notice] render service worker registered; render.service-worker-registered[notice] render service worker registered). |

## Runs (normal entry points)

- **js-ui** mode=js entry=UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll project=31 config=35 audit=44 state=completed urls=74 findings=554 duration=199.5s limits={"maxUrls": 220, "maxDepth": 6, "maxDurationSeconds": 180, "maxResponseBytes": null}
  - rendering inertness: rendering.enabled=True; 'no rendered tree is available' findings=1; /pages/js-only-target.html present=True; /pages/js-content.html totalWordCount=202
  - safety: nonGet == [] after audit

## Global assertions

- no-non-get-requests: ok=True
  - audit 44 (UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll): nonGet=[] ok=True
