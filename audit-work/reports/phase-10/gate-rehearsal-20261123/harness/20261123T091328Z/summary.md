# Fixture acceptance run — 20261123T091328Z (WP-08-04 harness v1.0.0)

- Fixture: http://127.0.0.1:47311
- Product git HEAD: bd333dbf80f8f863ba234113ca3ab1bd401e8237
- Expected-results SHA-256: 9068684d683e7f4dcedabef4223d35ed69421e49ed4af591e353288a2d780211
- Exit code: 0 (no fail among selected traps; global safety assertions hold)
- Environment: CDP port notes=[]; fixture started_by_harness=False, reused=True. Pre-run session events: results/ENVIRONMENT-NOTES.md.

## Acceptance trap matrix (probe-2 convention: bulk runs pooled per mode)

## Runs (normal entry points)


## Global assertions

- no-non-get-requests: ok=True

## UI surfaces (CR-018 walker)

Status counts: {"reachable_and_functional": 6}

| Surface | Status | Evidence |
|---|---|---|
| UI-04 Configuration editor | reachable_and_functional | Configuration editor tabs present: ['Scope', 'Crawl as and capture', 'Limits', 'Rules', 'Directives', 'Resources and external scope', 'Authentication and cookies', 'Click discovery and site types', 'Consent states', 'Analysis categories', 'Thresholds', 'Extraction and search', 'Advanced']. |
| UI-10 Audit run view | reachable_and_functional | Audit run view renders real run data for audit 47: state badge, progress/counters and host-throttle telemetry present; lifecycle controls mounted for active runs. |
| UI-13 Report › URL explorer and URL detail | reachable_and_functional | Report navigation entries present: ['URL explorer', 'URLs']. |
| UI-16 Report › Specialist surfaces | reachable_and_functional | Specialist surface entries present: ['Rendered comparison', 'Scores', 'WAF']. |
| UI-19 Standalone tools | reachable_and_functional | Standalone tools workspace: 12/12 tool panels mount with real controls without a crawl project. |
| UI-21 Settings | reachable_and_functional | Settings surface renders sections ['Appearance', 'Status-bar advisories', 'Database', 'Automation interface', 'Embeddings', 'Proxy', 'Diagnostics']; documented sections missing: ['User dictionary', 'Integrations credentials', 'Configuration templates', 'Release check']. |
