# 28 — WP-12-12 / D-073: compare observations within a visit

Use the queue’s common packet and backend slot. Create only `app/src/backend/CrawlForge.Intelligence/MarTech/Consent/ConsentSequencing.cs` and `app/tests/CrawlForge.Intelligence.Tests/MarTech/ConsentSequencingTests.cs`.

`ConsentModeAnalyzer.cs:132–135` filters for parameters; `ConsentStateProvenance.cs:14–19` is not a pair of source timestamps. Neither can date a first request. Implement only the pure three-way comparison in CR-035 §1. Require explicit evidence of same visit, comparable clocks and complete timing plus two nullable source instants. Fail closed when the caller lacks proof. No new wire types, parsing, wall clock, URL storage, capture changes or finding changes.

Test strict earlier/later, equal instants including equivalent offsets, each absent, both absent, incomparable clocks, separate visits and incomplete timing even when times appear ordered. The first hit need not carry gcs/gcd. No consent/compliance inference or comparison to default time. Return passing common checks and specify what the future capture caller must prove before invoking it.
