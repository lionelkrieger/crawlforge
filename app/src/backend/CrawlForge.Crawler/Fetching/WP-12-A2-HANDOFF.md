# WP-12-A2 Handoff — TLS Outcome Contract Amendment (D-046)

Status: **completed** (lead-built serialized amendment, wave-12-V1A, 2026-12-13).
Consumers: **WP-12-03 reopen** (CAP-D2-112/118 fact-driven rules) and **WP-12-17**
(V1W wiring gate). Read together with `WP-12-03-HANDOFF.md` §4.6.

## 1. What landed

| Layer | Surface | Shape |
| --- | --- | --- |
| Fetch | `HttpFetchResult.TlsOutcomeJson` | additive `[AdditiveMember] string?` (record body, init-only); null = no TLS facts (plain HTTP / baseline) |
| Transport | `CrawlTargetTransportFactory.CreateWithTlsCapture(timeoutSeconds, recorder, certificateValidation?)` | opt-in seam; baseline `Create()` untouched; automatic redirects stay disabled; system proxy defaults apply |
| Recorder | `TlsOutcomeRecorder` (`TlsOutcomeCapture.cs`) | keyed by `host:port` (pooled connections reuse the last handshake outcome); `GetOutcomeJson(url)` is https-only |
| Fetcher | `HttpFetcher` 12th optional ctor param `tlsOutcomeRecorder` | success path attaches `GetOutcomeJson(finalUrl)`; without a recorder the member stays null |
| Schema | migration **v8** `tls-outcome-columns` | single `AddColumnOperation`: `url_records.tls_outcome_json` (Json, nullable); excluded from the v3 FK-rebuild shape |
| DTO | `UrlRecordDto.TlsOutcomeJson` | additive `[AdditiveMember] string?`; reflection mapping → `tls_outcome_json` (no SchemaNames change) |
| Wire | URL-detail `tlsOutcome` (`TlsOutcomeWire`) | `AuditWireMapper.ToTlsOutcomeWire` deserializes the stored JSON; null/whitespace/malformed → null |
| Frontend | `contracts/api/audits.ts` `TlsOutcome` + `UrlDetail.tlsOutcome?` | parity-locked by `FrontendMirrorParityTests` |
| Rule keys | 8 `security.*` constants promoted into `Contracts.Constants.FindingRuleKeys` | verbatim from `SecurityRuleKeys`; catalog now 78 keys; TS mirror extended in lockstep |

## 2. The outcome JSON document (camelCase, frozen)

```json
{
  "scheme": "https",
  "tlsVersion": "Tls13",
  "certificateStatus": "self-signed",
  "certificateSubject": "CN=localhost",
  "certificateIssuer": "CN=localhost",
  "certificateNotAfter": "2026-12-14T10:00:00.0000000Z",
  "handshakeSucceeded": true,
  "failure": null
}
```

- `tlsVersion`: `SslProtocol.ToString()` on success (`Tls12`/`Tls13`); **null on handshake failure**.
- `certificateStatus` tokens: `valid` / `invalid` / `expired` / `self-signed` / `unknown`
  (mirror the Audit `CertificateStatus` vocabulary without a project reference;
  classification is local-only, `X509Chain` with `RevocationMode.NoCheck` — no extra outbound traffic).
- `certificateNotAfter`: UTC round-trip (`"O"`) format; null when no certificate was observed.
- Failure path: `handshakeSucceeded: false`, `failure` = handshake error message.
  On Windows the `SslStream.RemoteCertificate` getter rethrows after a failed
  handshake; the recorder guards this and reports `unknown` certificate facts.

## 3. WP-12-17 wiring needs (V1W gate)

1. **Composition**: the engine's crawl transport switches from
   `CrawlTargetTransportFactory.Create(...)` to `CreateWithTlsCapture(...)` with a
   per-audit `TlsOutcomeRecorder`, and passes the recorder into `HttpFetcher`.
   The robots-cache transport may stay on baseline `Create` (robots facts do not
   need TLS outcomes; §4.4.1 resilience is WP-12-19 territory).
2. **Persistence — success path**: store `fetchResult.TlsOutcomeJson` on the
   `UrlRecordDto` (additive member already mapped; no repository change needed).
3. **Persistence — failure path (§5.4)**: on `FetchFailedException` with
   `Kind == FetchFailureKind.Tls`, read `recorder.GetOutcomeJson(failedUrl)` and
   store it on the URL record even though the fetch failed. TLS is non-transient
   (no retry), so the recorded failure outcome is the final fact.
4. **UI-13**: mount `tlsOutcome` in the UrlDetailPanel (the wire member and TS
   mirror are ready; display mounting was explicitly handed to WP-12-17).
5. **Fixture gate**: the `--tls` fixture-acceptance run (mixed-content trap)
   needs `--tls-cert`/`--tls-key` material and the WP-12-03 reopened rules;
   run it at the V1W gate, same precedent as the `--robots-503` gate-run note.

## 4. WP-12-03 reopen instructions (CAP-D2-112 / CAP-D2-118)

1. Switch `CrawlForge.Audit.Security.SecurityRuleKeys` to **delegate** to the
   promoted `Contracts.Constants.FindingRuleKeys` constants (keep the member
   names; the strings are frozen and parity-locked on both sides).
2. Arm the two dormant evaluators (options currently default `false`):
   - **CAP-D2-112 `security.certificate`**: consume the stored TLS outcome —
     `certificateStatus` ∈ {`invalid`, `expired`, `self-signed`, `unknown`} or
     `handshakeSucceeded: false` → finding. Map the JSON tokens onto the
     `CertificateStatus` enum (`Valid`/`Invalid`/`Expired`/`SelfSigned`/
     `NotMeasured`/`Unknown`); absent outcome = `NotMeasured` (no finding).
   - **CAP-D2-118 `security.tls`**: `tlsVersion` below the configured floor
     (e.g. `Tls10`/`Tls11` or null-with-success) → weak-configuration finding.
3. Delete the D-046 dormancy remark in `SecurityRuleKeys.cs` once armed.
4. The `--tls` fixture run then exercises the mixed-content trap end-to-end.

## 5. Verification evidence (2026-12-13, SDK 10.0.404 from `app/`)

- `CrawlForge.Contracts.Tests`: **92/0** (incl. new additive-policy facts,
  security-key promotion lock, TS mirror shape lock, catalog count 70→78).
- `CrawlForge.ContractConformance.Tests` (`KnownGap!=WP-09-06`): **148/0**, 8 skipped —
  incl. `TlsOutcomeConformanceTests` 4/4 (real fetch → real SQLite persistence →
  real URL-detail route; baseline null; failure outcome; fresh-DB v8 proof).
- `CrawlForge.Crawler.Tests --filter FullyQualifiedName~Fetching`: **179/0**
  (incl. `TlsCaptureTests` 7/7 over real loopback HTTPS sockets); full suite 1232 tests, 0 failures after the boundary-comment fix.
- `CrawlForge.Data.Migrations.Tests`: **64/0**, 3 MySQL-gated skips
  (incl. `TlsOutcomeMigrationTests` 4/4: catalog v8, fresh nullable column,
  double-apply idempotence, incremental v7→v8; consent v7 assertions updated 7→8).
- `CrawlForge.Audit.Tests`: **1038/0** (regression).
- `dotnet build CrawlForge.sln -c Debug`: 0 warnings / 0 errors.
- Governance analyzer `--fail-on-violation`: **PASS** (818 files, 0 violations).
- Frontend `npm run typecheck` + `npm run build`: clean.

## 6. Plan correction (orchestrator grant)

`tests\CrawlForge.Data.Migrations.Tests\` was added to WP-12-A2 `owned_paths`
by orchestrator plan correction (D-048): the v8 ledger version necessarily
breaks the four hardcoded version-7 assertions in `ConsentStateMigrationTests`,
and the new `TlsOutcomeMigrationTests` belongs beside its v7 sibling.
Precedent: WP-12-02 Performance-folder grant.