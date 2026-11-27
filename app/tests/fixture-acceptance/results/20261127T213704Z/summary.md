# Fixture acceptance run — 20261127T213704Z (WP-08-04 harness v1.0.0)

- Fixture: http://127.0.0.1:47311
- Product git HEAD: 547f75fee2cecdd37d3787f501fb7f2034ae7f9a
- Expected-results SHA-256: 9068684d683e7f4dcedabef4223d35ed69421e49ed4af591e353288a2d780211
- Exit code: 0 (no fail among selected traps; global safety assertions hold)
- Environment: CDP port notes=[]; fixture started_by_harness=True, reused=False. Pre-run session events: results/ENVIRONMENT-NOTES.md.

## Acceptance trap matrix (probe-2 convention: bulk runs pooled per mode)

| Mode | pass | partial | fail | not_testable |
|---|---:|---:|---:|---:|
| adaptive | 0 | 0 | 0 | 2 |

### Mode adaptive

| Trap | Result | Evidence |
|---|---|---|
| js-only-link | not_testable | D-024 (S1): adaptive mode renders a sample per pattern group and switches only on material change (03/03 §5.6.1), so it does not guarantee a rendered capture of /pages/js-link.html; js-only-link is not_testable in adaptive. JS mode proves JS-only-link discovery for criterion #50. |
| late-meta-change | not_testable | trap requires dual capture; --mode adaptive does not dual-capture every page (expected-results.json capture='dual'). |

## Runs (normal entry points)

- **adaptive-ui** mode=adaptive entry=UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll project=38 config=42 audit=51 state=completed urls=135 findings=1219 duration=84.5s limits={"maxUrls": 220, "maxDepth": 6, "maxDurationSeconds": 180, "maxResponseBytes": null}
  - rendering inertness: rendering.enabled=False; 'no rendered tree is available' findings=107; /pages/js-only-target.html present=False; /pages/js-content.html totalWordCount=None
  - safety: nonGet == [] after audit

## Global assertions

- no-non-get-requests: ok=True
  - audit 51 (UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll): nonGet=[] ok=True
