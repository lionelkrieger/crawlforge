# 29 — CR-036 B / D-070: locate the transaction boundary

Fresh LongCat-2.6-Flash-Preview, read-only, explicit assignment only. Read AGENTS.md, roster, CR-036 B, 02/01 §8.1 and 05/01 §10.2. No writes, builds, live data, network, Git mutations or follow-on implementation. This is preparation for the single corrective workpiece, not a separate claim.

Verify `ScoringRecomputeCoordinator.cs:62–66,101–144` against HEAD. Trace a suppression edit, flag writes, scoring reads, recorder, summary readers and audit deletion to actual provider connections/transactions. Which operations escape a rollback? Which existing primitive, if any, can serialize both providers without a UI lock? Distinguish zero findings from incomplete inputs. Check how a lost POST response could reconcile via GET.

Return file:line evidence, minimal proposed grants and a failure-injection matrix for conflicts, cancellation, rollback, unrelated metrics and reader consistency. Mark unproved assumptions explicitly. Stop at 30 minutes, unavailable source or need for execution; report partial evidence. No new WP number, schema decision or acceptance claim.
