# Fixture acceptance run — 20261123T085740Z (WP-08-04 harness v1.0.0)

- Fixture: http://127.0.0.1:47311
- Product git HEAD: bd333dbf80f8f863ba234113ca3ab1bd401e8237
- Expected-results SHA-256: 9068684d683e7f4dcedabef4223d35ed69421e49ed4af591e353288a2d780211
- Exit code: 0 (no fail among selected traps; global safety assertions hold)
- Environment: CDP port notes=[]; fixture started_by_harness=False, reused=True. Pre-run session events: results/ENVIRONMENT-NOTES.md.

## Acceptance trap matrix (probe-2 convention: bulk runs pooled per mode)

| Mode | pass | partial | fail | not_testable |
|---|---:|---:|---:|---:|
| dual | 2 | 1 | 0 | 0 |

### Mode dual

| Trap | Result | Evidence |
|---|---|---|
| js-only-link | pass | audit 45: /pages/js-only-target.html discovered under JS capture; rendered-link reporting render.links-delta[notice] render links delta. |
| script-injected-content | pass | audit 45: rendered word count=202 with render.text-delta reporting. |
| late-meta-change | partial | audit 45: /pages/late-meta.html has raw-vs-rendered deltas but required evidence is incomplete (title-delta=ok; canonical-delta=MISSING; rendered-only-noindex(critical+direction+dual)=ok); findings: accessibility.landmark-main[warning] The page has no main landmark (main element or role="main").; content.thin-text[notice] content thin text; content.metrics[notice] content metrics; mobile.responsiv |

## Runs (normal entry points)

- **dual-ui** mode=dual entry=UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll project=32 config=36 audit=45 state=completed urls=136 findings=1020 duration=161.0s limits={"maxUrls": 220, "maxDepth": 6, "maxDurationSeconds": 180, "maxResponseBytes": null}
  - rendering inertness: rendering.enabled=False; 'no rendered tree is available' findings=1; /pages/js-only-target.html present=True; /pages/js-content.html totalWordCount=202
  - safety: nonGet == [] after audit

## Global assertions

- no-non-get-requests: ok=True
  - audit 45 (UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll): nonGet=[] ok=True
