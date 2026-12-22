# Pre-V3 isolated app data (D-068 / scoped AH-20)

Cold fixture launches now allocate a fresh absolute temporary directory, pass it to Electron and the backend, and resolve REST and MCP discovery only from that directory. The debug launcher also stores its transcript there. With the override set, Electron creates a per-run Chromium profile before acquiring its instance lock. Normal application launches keep their existing paths. There is no automatic data deletion. Fixture and CDP ports can be assigned separately per worktree; shutdown matches the launched profile as well as the port.

## Evidence

- Electron workspace typecheck passed. Fixture judge tests: 67 passed. Node MCP helper syntax check passed.
- Two concurrent cold launches on the same checkout used CDP 9294/9295, fixture 47341/47342, backend 51040/51038, and distinct data directories `crawlforge-fixture-kxisygu5` and `crawlforge-fixture-e2gbg_wu`. Both reached the hub and shut down cleanly, with no residual processes. Evidence: `%TEMP%/crawlforge-isolation-a/20261222T114404Z` and `%TEMP%/crawlforge-isolation-b/20261222T114404Z`. These were launch checks, not UI-02 acceptance (UI-02 was not reachable in the walker-only runs).
- A fresh isolated audit on the nondefault fixture port started from UI-04, completed with 139 URLs, passed the noindex assertion, and recorded `nonGet == []`; UI-04 was reachable and functional. Evidence: `%TEMP%/crawlforge-isolation-audit/20261222T114654Z`.

This pass does not claim concurrent builds from two separately provisioned worktrees, MCP end-to-end acceptance, or a full Phase 12 gate. No rule, UI verdict, or product acceptance criterion was relaxed. The owner-authorized review is self-review, not independent review.
