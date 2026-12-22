# Phase 12 serialized contract and wiring handoff

The owner authorized preparation and implementation of the amendments below. This report is a handoff, not a ledger update or gate sign-off. Keep the contract changes serialized; the orchestrator owns the ledger and re-locks contracts after verification.

## WP-12-10: schedule wire and client context

- CR-026 already specifies `recurrence` instead of `cron`. Implemented the REST create/update/response and field-validation rename, TypeScript mirror, and fixture/conformance inputs. The current MCP schedule tool (`run-schedule-now`) only accepts `scheduleId`; there is no recurrence field to rename there. Schedule route tests (7) and frontend typecheck passed. Filtered REST conformance was started but did not finish within the three-minute command limit; no conformance pass is claimed.
- A separate schema-bearing amendment is required for the shared client record, optional project association, and project-local overrides (CR-012). Cover the persistence interface, SQLite migration and provider schema policy, REST CRUD and association, and the frontend wire mirror. Verify migration on both existing and fresh local data, CRUD, and isolation of overrides between projects sharing a client. Do not re-enable external DB provider selection or add new remote calls.

## WP-12-12: analytics evidence

- The existing `AnalyticsResponseWire` and TS mirror expose aggregate tags and consent plus findings. Preserve those fields; add explicit per-page event and tag-hit evidence, bounded and paged, carrying the existing URL identity, observed event/tag and consent state. Use persisted capture evidence; no frontend inference from aggregate counts. REST and MCP must use the same vocabulary and source projection. Prove the fixture `/collect` hit with `consent=none`, the corresponding finding, and the recorded dataLayer events for `/pages/consent.html`.

- Implemented an additive `urlId` query and `dataLayer` response on the existing analytics route, with cross-audit isolation, using bounded observations stored in the existing URL inventory. Added a searchable page picker and evidence table. Host build, 57 MarTech tests, 7 Analytics/GEO route tests, and the focused frontend test passed.
- Live rendered fixture attempt timed out after logging two tag hits and `nonGet == []`. A read-only check of the isolated run database confirmed the rendered inspection for `/pages/consent.html` was persisted but contained zero events. The current fixture does not push any `window.dataLayer` events, and the current inspector derives events from script text rather than reading the runtime array. The WP-12-12 done_when is not met. Follow up with bounded runtime capture and a fixture that exercises it (without changing the existing `/collect` consent assertion), then prove REST/MCP parity and the normal UI path.

- Follow-up: CDP now samples the live array before post-snapshot click discovery, with a 500 ms evaluation timeout, 100 positions, and 128 characters per retained event name. Arbitrary event payload fields are not retained. The append-only `RenderedDataLayer` artifact (7) carries runtime evidence; REST prefers it over older script-inspection results. No schema migration was needed. The fixture's external tag script now pushes `fixture_page_view`; it still sends the same `/collect` request and the existing verdict is unchanged. This fixture change was self-reviewed under the owner waiver.
- Live evidence: `%TEMP%/crawlforge-datalayer-proof-smzwl7nd/data-layer.json` records `fixture_page_view` at position 0 with `source: runtime` from an isolated, one-URL JS audit of `/pages/consent.html`, through the live analytics REST endpoint. This is runtime capture evidence, not the full UI walk or MCP gate. Host build, 94 contract tests, 8 Analytics/GEO tests, and 31 focused frontend tests passed.

## WP-12-13 / WP-12-16: Electron plugin binding ownership

- Assign `app/src/electron/src/main.ts` to serial V3 wiring. Bind the scanner/startup and hydration paths there only after the plugin components are ready. Retain no-network default, sandbox isolation, and per-plugin failure isolation; prove the normal UI path and lifecycle. The owner waived independent review for this work; label any author review as self-review.
