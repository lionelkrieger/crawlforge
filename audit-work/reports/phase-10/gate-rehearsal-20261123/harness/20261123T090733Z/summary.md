# Fixture acceptance run — 20261123T090733Z (WP-08-04 harness v1.0.0)

- Fixture: http://127.0.0.1:47311
- Product git HEAD: bd333dbf80f8f863ba234113ca3ab1bd401e8237
- Expected-results SHA-256: 9068684d683e7f4dcedabef4223d35ed69421e49ed4af591e353288a2d780211
- Exit code: 1 (2 selected trap verdict(s) FAIL: adaptive:js-only-link, adaptive-ui:js-only-link)
- Environment: CDP port notes=[]; fixture started_by_harness=False, reused=True. Pre-run session events: results/ENVIRONMENT-NOTES.md.

## Acceptance trap matrix (probe-2 convention: bulk runs pooled per mode)

| Mode | pass | partial | fail | not_testable |
|---|---:|---:|---:|---:|
| adaptive | 0 | 0 | 1 | 1 |

### Mode adaptive

| Trap | Result | Evidence |
|---|---|---|
| js-only-link | fail | audit 47: rendering was exercised but /pages/js-only-target.html was not discovered (source /pages/js-link.html present=True). |
| late-meta-change | not_testable | trap requires dual capture; --mode adaptive does not dual-capture every page (expected-results.json capture='dual'). |

## Runs (normal entry points)

- **adaptive-ui** mode=adaptive entry=UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll project=34 config=38 audit=47 state=completed urls=135 findings=1218 duration=76.5s limits={"maxUrls": 220, "maxDepth": 6, "maxDurationSeconds": 180, "maxResponseBytes": null}
  - rendering inertness: rendering.enabled=False; 'no rendered tree is available' findings=108; /pages/js-only-target.html present=False; /pages/js-content.html totalWordCount=None
  - safety: nonGet == [] after audit

## Global assertions

- no-non-get-requests: ok=True
  - audit 47 (UI Start audit button (CDP) + UI-04 capture-mode selection + REST limit-bounding + REST poll): nonGet=[] ok=True
