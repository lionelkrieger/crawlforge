# WP-12-13 progress

## 2026-12-23 — audit started

- Read `AGENTS.md`, the WP-12-13 plan entry, architecture §6.2–6.8, and builder rules.
- Baseline is checkpoint `8d16797`; assigned plugin source/test paths were clean at audit start.
- Existing unrelated working-tree changes, including `main.ts` and `preload.ts`, will not be touched.
- Audit findings: hook delivery has no ACK/timeout/failure counting; changed integrity does not block reload; grant changes do not rebuild hosts; network grant selections are not intersected with manifest declarations; the frame shim does not verify `event.source`.
- Discovery gaps: scanner directory order is unsorted and the Electron prefilter accepts loose semver while omitting required description/engine validation.
- Contract gaps: `app.getInfo`, `api.get`, `hub.subscribe`, storage and logging are absent; completion carries only the hub counters rather than `AuditDashboardSummary`; contributions are emitted before `onLoad` finishes.
- Existing tests use synthetic message capture. A new `PluginLifecycleConformanceTests` suite will execute the real generated shim plus sample entry against real registry/manager/store bus/hub demux components.
- WP-12-16 owns hydration/startup scan, delegate/filesystem/preload binding, store wiring, Settings mounting, and final fixture/UI proof; these remain hand-off items.

## 2026-12-23 — lifecycle/security implementation started

- Adding ACK-based per-hook timeouts, consecutive-failure quarantine, integrity re-consent, and immediate security-context rebuilds without editing `store/`.
