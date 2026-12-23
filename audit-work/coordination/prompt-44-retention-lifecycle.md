# 44 — WP-12-10 / D-075 A-01 maintenance call graph

Explicit Flash dispatch only. Read AGENTS, roster, phase WP-12-10, D-075 and wp12-10-retention-safety. Static only: no edits, builds, installs, Git writes, network, data or host. Check current status. Stop on unrelated work, ambiguity or 30 minutes.

Trace all constructors and consumers of SchedulingOptions, RetentionPolicy and IRetentionPruner, including explicit retention requests and overrides. Find whether age-only housekeeping for detached runs and automation logs already has a separate entry point. Identify the smallest safe boundary for default last ten per project without reinterpreting explicit callers, using magic values or violating locked contracts. Check soft-delete, unfinished audits and live readers against actual state transitions and tests. Distinguish evidence from missing product policy. Return path:line, amendment needs and negative controls; do not implement.
