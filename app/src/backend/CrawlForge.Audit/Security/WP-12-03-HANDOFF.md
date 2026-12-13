# WP-12-03 — Security Rules handoff (builder cf-wp-12-03, longcat/LongCat-2.5-Preview)

| Field | Value |
|---|---|
| Workpiece | WP-12-03 — Security Rules: HTTPS, Certificates, Headers, Mixed Content, Cookies, TLS |
| Builder | cf-wp-12-03 (successor #2; successors #0/#1 died with no closing report) |
| Model / tier | `longcat / LongCat-2.5-Preview` — standard tier (D-045) |
| Status | ready-to-verify (implementation + tests + governance green; **not committed** — lead reviews/commits) |
| Owned paths | `app\src\backend\CrawlForge.Audit\Security\`, `app\tests\CrawlForge.Audit.Tests\Security\` |

---

## 1. Scope delivered (D-046 ruling)

Six implementable capabilities + the WAF specialist **data** binding. Rule keys,
categories and severities are the locked vocabulary: category
`AuditCategory.SecurityAndProtocol` (12, wire `securityandprotocol`), severities
from `FindingSeverity` (no `Critical` token exists — Error is the top, §7.18
convention).

| Capability | Rule key | Severity | Where |
|---|---|---|---|
| CAP-D2-111 non-HTTPS page | `security.https` (`check=https-usage`) | Warning | `SecurityRuleAnalyzer` |
| CAP-D2-111 insecure form action | `security.https` (`check=insecure-form-action`) | Error | `SecurityRuleAnalyzer` |
| CAP-D2-111 absent HTTP→HTTPS redirect | `security.https` (`check=missing-https-redirect`) | Notice, **site-wide** (`UrlId = null`) | `SecuritySiteAnalyzer` |
| CAP-D2-113 HTTP security headers | `security.headers` | Warning | `SecurityRuleAnalyzer` |
| CAP-D2-114 mixed content | `security.mixed-content` (Error active / Warning passive) | Error/Warning | `SecurityRuleAnalyzer` |
| CAP-D2-115 cookie security attributes | `security.cookie-attributes` | Warning | `SecurityRuleAnalyzer.AnalyzeCookies` |
| CAP-D2-116 insecure external resources | `security.insecure-resource` | Warning | `SecurityRuleAnalyzer` |
| CAP-D2-117 information disclosure | `security.disclosure` (`kind=header|directory-listing|verbose-error`) | Warning | `SecurityRuleAnalyzer` |
| CAP-D2-X01 WAF specialist surface data | — (view model `WafSpecialistDetection`/`WafSpecialistSummary`) | — | `WafSpecialistSurface` |

### Design decisions worth review

1. **Served-URL resolution (new).** `ResolveServedUrl` reads
   `url_records.timing_json.finalUrl` first, then `HttpFetchResult.FinalUrl`, then
   the canonical URL. Rationale: the execution engine reconstructs
   `HttpFetchResult.FinalUrl` from `url.CanonicalUrl`
   (`AuditExecutionEngine.cs:3351`), so the inherited `ResolvePageUrl` judged a
   page by its **source** URL and would report `security.https` for a page whose
   `http://` source was 30x-redirected to HTTPS. The stored fetch outcome is the
   authoritative fact (§5.4/§9.6). Tolerant: a missing/invalid timing payload
   falls back.
2. **Absent HTTP→HTTPS redirect is a site-wide aggregation pass**, not a per-URL
   finding. A redirect is a property of the host; a per-URL "no redirect"
   finding is indistinguishable from the non-HTTPS-page finding and would fire
   once per URL. `SecuritySiteAnalyzer.AnalyzeSiteAsync(auditId)` pages
   `url_records` (500/page), needs **stored facts only**, and emits **one**
   `UrlId = null` finding with a bounded 50-URL evidence sample.
3. **Insecure form actions are split out of mixed content.** The §7.4 row lists
   "mixed content" and "insecure form actions" as separate items, so `<form
   action=http://…>` on an HTTPS page is reported once under
   `security.https`/`insecure-form-action` (Error) and is excluded from the
   mixed-content sweep (no double report). Form actions are also excluded from
   `security.insecure-resource`.
4. **Bug fix inherited from builder #1:** `x-frame-options` was reported
   *missing* even when a CSP `frame-ancestors` directive was present (the CSP
   fallback was only reached when the header existed but was empty). The options
   baseline documents the CSP equivalence; now honoured in the missing branch.
5. **`SecurityFindingPersistence` retained** (family-owned emission seam) and
   proven behaviourally identical to the shared `FindingEmitter` for security
   drafts (suppression + `firstSeenAuditId`). See §4 for the wiring choice.

---

## 2. D-046 — certificate/TLS reconciliation (BLOCKED-ON-CONTRACT)

**Ruling:** CAP-D2-112 (certificate validity) + CAP-D2-118 (basic TLS
configuration) are blocked-on-contract; do not implement or invent TLS/cert
findings. The serialized WP-12-A2 amendment lands after V1 and reopens WP-12-03
for those two rules.

**Reconciliation choice: keep dormant, armed, default-off (documented).**
`SecurityRuleAnalyzer.AnalyzeTransport` / `EvaluateCertificate` / `EvaluateTls`
and the `SecurityTransportFact` consumption shape are retained (they were
committed by the lead's compile unblock), but:

* `SecurityRuleOptions.CertificateValidity` and `.TlsConfiguration` **default to
  `false`** (D-046 comment on each). The other six stay on.
* The per-URL pass **cannot** emit `security.certificate` / `security.tls`: the
  inherited branch that emitted a `certificate-validity` Notice ("measurement =
  not-recorded") when an HTTPS fetch failed was **removed** — it invented a
  certificate verdict from page context, which D-046 forbids.
* Proof: `SecurityFindingConformanceTests.CertificateAndTlsChecks_StayDormantWithoutFacts`
  (default options produce neither key, and `AnalyzeTransport` stays silent even
  when handed an observation that would otherwise fire) and
  `SecurityRuleOptionsTests.Defaults_KeepCertificateAndTlsDormantPerD046`.
* **WP-12-17 must not call `AnalyzeTransport`.** The call site belongs to the
  WP-12-A2 reopen.

### Blocker evidence + minimal additive shape (for WP-12-A2)

* Spec: `architecture\03-crawl-engine\02-frontier-fetching-and-waf.md` §5.4
  mandates TLS-outcome recording ("Recorded per response: … and TLS outcome").
* Gap: `CrawlForge.Contracts\Crawl\FetchingContracts.cs` `HttpFetchResult` has no
  TLS member; `UrlRecordDto` (`Entities\CrawlEntities.cs`) has no TLS member;
  `url_records` has no JSON carrier.
* Proposed minimal shape (matches the WP-12-A2 deliverable text):
  `HttpFetchResult.TlsOutcomeJson` (string?) → `url_records.tls_outcome_json`
  (nullable, migration v8) → `UrlRecordDto.TlsOutcomeJson` (`[AdditiveMember]`)
  → URL-detail wire `tlsOutcome`.
* Producer note: `HttpClientHandler` → `SocketsHttpHandler` TLS capture
  (connect callback), without changing redirect/retry/proxy behaviour.
* Reopen work: adapt `TlsOutcomeJson` → `SecurityTransportFact` and delete the
  D-046 dormancy (turn the two options on) when facts exist.

---

## 3. Cookie layering (lead ruling) — adapter contract for WP-12-17

Dependency-free `CrawlForge.Audit.Security.CookieSecurityFact`
(`SecurityFacts.cs`) is the consumption shape. Source member (Crawler, read-only,
no Audit→Crawler reference):

```
CrawlForge.Crawler.Politeness.AuditCookieJar.SecurityObservations
  → IReadOnlyList<CrawlForge.Crawler.Politeness.CookieSecurityObservation>
```

Adapter = **verbatim copy**; the 10 positional members already match 1:1:

`Name, Domain, Path, Secure, HttpOnly, SameSite, IsSession, ExpiresAt, SourceUrl, ObservedAt`

Call `SecurityRuleAnalyzer.AnalyzeCookiesAsync(urlId, facts)` (or the sync
`AnalyzeCookies`) in the analyze phase, once per URL that received cookies.
Dedup is by `Name|Domain|Path`, latest `ObservedAt` wins; findings are
`security.cookie-attributes` (Warning) naming each missing attribute in
`issues[]`.

---

## 4. Wiring needs for WP-12-17 (slice V1)

1. **DI / rule-host registration** — add `SecurityRuleAnalyzer` to the injected
   `IAuditRuleAnalyzer` family (composition root → `AuditRuleHost`), and
   `SecuritySiteAnalyzer` as a singleton over `IReadRepository<UrlRecordDto>`.
2. **`AuditRuleCatalog.Register`** the eight security keys (category
   `SecurityAndProtocol`; severities as in §1; the two dormant keys registered
   too so the reopen needs no wiring change). Suggested priorities: mixed-content
   85, insecure-form-action 85, headers 60, https 55, disclosure 50,
   insecure-resource 45, cookie 40, certificate 60, tls 50. This is the same
   pattern as the WP-11-A1 site-type seeds.
3. **Site pass invocation** — call `SecuritySiteAnalyzer.AnalyzeSiteAsync(auditId)`
   **once per audit** in the analysis phase (the `DuplicateMetadataAnalyzer`
   `AnalyzeSiteAsync` pattern) and emit the returned drafts.
4. **Emission choice (needs a lead ruling).** Two behaviourally identical paths
   exist: the family-owned `SecurityFindingPersistence` (tested end-to-end by
   this workpiece) and the shared `FindingEmitter` used by
   `AuditExecutionEngine`. Recommendation: emit security drafts through
   `SecurityFindingPersistence` so the family keeps its own seam; **if** WP-12-17
   prefers the shared emitter, delete `SecurityFindingPersistence` in that
   wiring workpiece rather than leaving two paths. Parity is proven by
   `SecurityFindingPersistenceTests.EmitAsync_MatchesTheSharedEmitterForSecurityDrafts`.
5. **Cookie adapter** — §3.
6. **Rule-key promotion (additive amendment, still open).** The `security.*`
   keys are builder-local constants (`SecurityRuleKeys`), following the WP-11-A1
   precedent. WP-12-A1 did **not** promote them (its `owned_paths` exclude
   Audit). A serialized additive amendment should append the eight constants to
   `Contracts.Constants.FindingRuleKeys`; `security.cookie-attributes` is already
   consumed by `AuditScoreWireConformanceTests`, so its spelling is frozen.
   This is **not** a blocker for the six capabilities (keys are open strings on
   the wire; `AuditRuleCatalog.Register` is the in-memory vocabulary).

## 5. WAF specialist surface mount (CAP-D2-X01)

`WafSpecialistSurface.Build(IReadOnlyList<WafDetectionDto>, IReadOnlyDictionary<long,string>?)`
is pure/offline and consumes the **real** WP-09-02 producer rows
(`waf_detections.evidence_json` camelCase `confidence` + `matchedFacets`;
provider/class via `EnumWireNames.ToWireValue`). The UI-16 component is built by
WP-12-08 and mounted by **WP-12-18** (V2W gate); WP-12-17 only needs to keep the
data available. Proven by
`SecurityFindingConformanceTests.WafDetections_BindOntoTheSpecialistSurfaceData`
(real `waf_detections` rows → real surface rows with provider/confidence/facets)
and `WafSpecialistSurfaceTests`.

---

## 6. Slice-gate proof steps (not run by this builder — no app launch)

`done_when` for WP-12-03 is proven at the wave-12-V1W gate after WP-12-17 lands:

1. **TLS fixture run (mixed-content trap).**
   `node app\tests\fixture-site\server.mjs --tls-cert cert.pem --tls-key key.pem`
   (cert/key per `app\tests\fixture-site\README.md`), seeds over `https://`.
   `GET /__fixture/reset` → run the audit → assert `/pages/mixed-content.html`
   carries `security.mixed-content` whose evidence `resolvedUrl` is
   `http://127.0.0.1:47312/static/pixel.png` (the fixture's deliberately insecure
   image) → `GET /__fixture/requests` → `nonGet == []`.
2. **Plain-HTTP fixture run (header + HTTPS-usage findings).**
   Assert fixture pages carry `security.headers` (the fixture sends only
   `Content-Type`, so all six baseline headers are missing) and
   `security.https`/`check=https-usage`; assert **one** site-wide
   `check=missing-https-redirect` row (`url_id IS NULL`) for the audit.
3. **UI walk.** UI-12 issue explorer lists the security findings for the fixture
   pages; UI-13 URL detail shows the same rows with evidence. (UI-16 WAF
   specialist walk is WP-12-18's V2W gate, component WP-12-08.)
4. **Cookie facts.** After WP-12-17's adapter, the `/cookie-gate/` fixture flow
   (Set-Cookie without Secure/HttpOnly/SameSite) should surface
   `security.cookie-attributes` — verify at the V1W gate.

---

## 7. Verification evidence (run from `E:\Crawlforge\app`, `CF_AGENT_ID=cf-wp-12-03`)

| # | Command | Exit | Result |
|---|---|---|---|
| 1 | `dotnet test tests\CrawlForge.Audit.Tests --filter FullyQualifiedName~Security` | 0 | **61 passed / 0 failed / 0 skipped** (61 total) |
| 2 | `dotnet run --project tools\governance-analyzer -- --root E:\Crawlforge\app\src --fail-on-violation` | 0 | `filesScanned: 803`, `0 violation(s)`, `passed: true` |
| 3 | `dotnet test tests\CrawlForge.Audit.Tests` (whole project, regression check) | 0 | **1010 passed / 0 failed** |

`global.json` pins SDK 10.0.404; no `dotnet` run from repo root; no Temp
override needed; no scratch/probe files. `git status` shows writes only under
the two owned paths (plus this handoff).

## 8. Changed / added files

**Modified** (`Audit\Security`): `SecurityRuleAnalyzer.cs` (served-URL resolution,
form-action check, mixed-content/insecure-resource split, header CSP fix, D-046
comment + removal of the invented certificate notice), `SecurityRuleOptions.cs`
(D-046 dormancy defaults + comments), `SecurityFacts.cs` (D-046 record + minimal
TLS shape), `SecurityRuleKeys.cs` (D-046 note).
**Added** (`Audit\Security`): `SecuritySiteAnalyzer.cs`.
**Added** (`tests\CrawlForge.Audit.Tests\Security\`): `SecurityFindingConformanceTests.cs`
(the named contract suite), `SecurityRuleAnalyzerTests.cs`,
`SecurityRuleOptionsTests.cs`, `SecurityFindingPersistenceTests.cs`,
`SecurityResourceScannerTests.cs`, `WafSpecialistSurfaceTests.cs`,
`SecuritySiteAnalyzerTests.cs`, `Support\SecurityTestSupport.cs`.

`SecurityResourceScanner.cs`, `SecurityFindingPersistence.cs`,
`WafSpecialistSurface.cs` were reviewed against the spec and left unchanged
(apart from the analyzer's new calls into them).

**Not committed** — lead reviews and commits.
