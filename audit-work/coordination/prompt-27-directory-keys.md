# 27 — WP-12-12 / D-073: assign each audited page to one direct directory

Use the queue’s common packet and backend slot. Create only `app/src/backend/CrawlForge.Intelligence/MarTech/AnalyticsDirectoryKey.cs` and `app/tests/CrawlForge.Intelligence.Tests/MarTech/AnalyticsDirectoryKeyTests.cs`.

CR-035 §2 defines the key before indexed aggregation. Confirm the existing crawler normalization representation and locate its producer first; report the exact member. Build a pure key derivation for that already normalized audited HTTP(S) URL, yielding normalized origin and direct directory. Never use a declared canonical target. Reuse existing normalization conventions; if input loses escaped separators or requires an unavailable dependency, stop with evidence. No fetch, persistence, route, query, DTO enumeration, invented empty key or new normalization policy.

Table-test `/`, `/offer`, `/blog`, `/blog/`, `/blog/post`, nested trailing slash, `/blogger/`, case, `%2F` within a segment, query/fragment, second host, scheme, default and nondefault ports. Demonstrate distinct URL IDs can share a key without deduplicating pages here. Finish with common checks and identify the eventual write-side call site; do not implement read-time scans.
