# 45 — WP-12-14 recovery purge investigation

Explicit Flash dispatch only. Read AGENTS, roster, WP-12-14 phase entry, 05/04 §10.5 and 06/01 §7.4. Check status first. Static only. No edits, builds, host, data, network, Git writes or action invocation. Never invoke purge. Stop on ambiguity, unrelated work or 30 minutes.

Trace recovery-service, DiagnosticsController, shell bridge and callers. Compare actual success, zero count, failed, malformed, offline and ready-state behavior. Establish whether one user request can trigger two destructive actions; compare registry semantics to direct filesystem scope. Identify confirmation and privacy boundaries, existing real producer/consumer tests, minimum grants and a safe disposable test strategy. Report paths and lines; no production recommendation that silently broadens offline deletion rights.
