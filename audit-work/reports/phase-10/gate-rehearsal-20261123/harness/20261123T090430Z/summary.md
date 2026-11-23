# Fixture acceptance run — 20261123T090430Z (WP-08-04 harness v1.0.0)

- Fixture: http://127.0.0.1:47311
- Product git HEAD: bd333dbf80f8f863ba234113ca3ab1bd401e8237
- Expected-results SHA-256: 9068684d683e7f4dcedabef4223d35ed69421e49ed4af591e353288a2d780211
- Exit code: 0 (no fail among selected traps; global safety assertions hold)
- Environment: CDP port notes=[]; fixture started_by_harness=False, reused=True. Pre-run session events: results/ENVIRONMENT-NOTES.md.

## Acceptance trap matrix (probe-2 convention: bulk runs pooled per mode)

| Mode | pass | partial | fail | not_testable |
|---|---:|---:|---:|---:|
| dual | 3 | 0 | 0 | 0 |

### Mode dual

| Trap | Result | Evidence |
|---|---|---|
| js-only-link | pass | audit 46: /pages/js-only-target.html discovered under JS capture; rendered-link reporting render.links-delta[notice] render links delta. |
| script-injected-content | pass | audit 46: rendered word count=202 with render.text-delta reporting. |
| late-meta-change | pass | audit 46: /pages/late-meta.html dual capture proves all three late changes (title-delta=ok; canonical-delta=ok; rendered-only-noindex(critical+direction+dual)=ok); raw title 'Raw title before script' vs rendered 'Rendered title after script', canonical -> late-meta-other.html, script-injected noindex flagged critical rendered-only with both captures' directives (render.noindex-delta[error] render  |

## Runs (normal entry points)

- **dual-ui** mode=dual entry=UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll project=33 config=37 audit=46 state=completed urls=136 findings=1020 duration=144.9s limits={"maxUrls": 220, "maxDepth": 6, "maxDurationSeconds": 180, "maxResponseBytes": null}
  - rendering inertness: rendering.enabled=False; 'no rendered tree is available' findings=1; /pages/js-only-target.html present=True; /pages/js-content.html totalWordCount=202
  - safety: nonGet == [] after audit

## Global assertions

- no-non-get-requests: ok=True
  - audit 46 (UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll): nonGet=[] ok=True
