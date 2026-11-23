# Fixture acceptance run — 20261123T082752Z (WP-08-04 harness v1.0.0)

- Fixture: http://127.0.0.1:47311
- Product git HEAD: 3b95f7d92b272710e09986cf05ad401348b79e40
- Expected-results SHA-256: 9068684d683e7f4dcedabef4223d35ed69421e49ed4af591e353288a2d780211
- Exit code: 0 (no fail among selected traps; global safety assertions hold)
- Environment: CDP port notes=[]; fixture started_by_harness=True, reused=False. Pre-run session events: results/ENVIRONMENT-NOTES.md.

## Acceptance trap matrix (probe-2 convention: bulk runs pooled per mode)

| Mode | pass | partial | fail | not_testable |
|---|---:|---:|---:|---:|
| js | 0 | 0 | 0 | 5 |

### Mode js

| Trap | Result | Evidence |
|---|---|---|
| js-only-link | not_testable | rendering is DETECTED inert in this js run (rendering.enabled=True; 'no rendered tree is available' findings=1; /pages/js-only-target.html present=True; /pages/js-content.html totalWordCount=202); /pages/js-only-target.html is absent although rendering.enabled=true. |
| script-injected-content | not_testable | rendering is DETECTED inert in this js run (rendering.enabled=True; 'no rendered tree is available' findings=1; /pages/js-only-target.html present=True; /pages/js-content.html totalWordCount=202); /pages/js-content.html totalWordCount=202 (raw markup only). |
| soft-404-client-route | not_testable | rendering is DETECTED inert in this js run (rendering.enabled=True; 'no rendered tree is available' findings=1; /pages/js-only-target.html present=True; /pages/js-content.html totalWordCount=202); /spa/does-not-exist is absent; the SPA shell is not rendered. |
| consent-banner | not_testable | rendering is DETECTED inert in this js run (rendering.enabled=True; 'no rendered tree is available' findings=1; /pages/js-only-target.html present=True; /pages/js-content.html totalWordCount=202); fixture tagHits=1; the banner script never runs. |
| service-worker | not_testable | rendering is DETECTED inert in this js run (rendering.enabled=True; 'no rendered tree is available' findings=1; /pages/js-only-target.html present=True; /pages/js-content.html totalWordCount=202); service-worker registration requires a rendered page. |

## Runs (normal entry points)

- **js-ui** mode=js entry=UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll project=30 config=34 audit=43 state=completed urls=90 findings=686 duration=193.5s limits={"maxUrls": 220, "maxDepth": 6, "maxDurationSeconds": 180, "maxResponseBytes": null}
  - rendering inertness: rendering.enabled=True; 'no rendered tree is available' findings=1; /pages/js-only-target.html present=True; /pages/js-content.html totalWordCount=202
  - safety: nonGet == [] after audit

## Global assertions

- no-non-get-requests: ok=True
  - audit 43 (UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll): nonGet=[] ok=True
