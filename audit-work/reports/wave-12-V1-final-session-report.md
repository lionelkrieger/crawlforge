# Wave-12 Slice V1 — Final Session Report to Owner (D-045 / D-042(4)(5))

Date: 2026-12-13, ~19:50 SAST (17:50Z). Orchestrator: lead.
Supersedes the interim `wave-12-V1-savant-close-report.md` (122402a, ~13:50 SAST)
as the session-end record. The Savant-close trigger was met and reported earlier;
this report closes the session with the full wave state, bake-off, escalations and
the D-042(5) cost gate.

## 1. Wave state — slice V1 + V1A + V1W all closed

| Wave | Workpieces | State |
|---|---|---|
| 12-V1 (builds) | A1, 01, 02, 03, 19, 20 | **6/6 closed** |
| 12-V1A (serialized amendment) | A2 | **closed**, contracts re-locked (D-048) |
| 12-03 reopen | CAP-D2-112/118 | **closed** (ece6684, D-046/D-048) |
| 12-V1W (wiring gate) | 17 | gate-proven (22f4128); hy4 second review CHANGES-REQUESTED (R2-1/R2-2) → **D-050 lead-built corrective + gate EXIT 0 + hy4 APPROVED re-review → RE-CLOSED `completed` 2026-12-14** (§8/§8a/§8b) |

Index: **41 completed / 27 pending / 0 in_progress / 0 blocked** (68 workpieces,
`check_buildplan.py` PASS, no ownership overlaps). WP-12-17 re-closed on the D-050
corrective gate + hy4 APPROVED re-review (§8b). V2 dispatch (D-051 roster confirmed,
`b3b08c6`) is unblocked; the D-042(5) owner cost gate is discharged.

## 2. Commit hashes (workpiece-ID messages, Co-Authored-By line)

| Workpiece | Build commit(s) | Ledger / record commit |
|---|---|---|
| WP-12-A1 (robots/crawl-input contract + fixture) | `ac04fa3`, `5e5f602`, `3132370` | retrospective review `4b90b36`; D-044 `4f2b0dc` |
| WP-12-20 (crawl inputs UI-04) | `b5fa029` | `ff4f270` |
| WP-12-19 (robots resilience + governance + harness) | `e2243d6` | `46aa683` |
| WP-12-01 (rendered performance pipeline) | `d26c69b` | `0ad68ed` |
| WP-12-03 (security rules, 6/8 D-046 scope) | `b6c6cd2` (+ lead compile unblock `980f726`, `5bf3d0c`) | `b452b0c` |
| WP-12-02 (accessibility engine + UI-16 surfaces) | `9a552f4` | `f3db093` (D-047) |
| WP-12-A2 (TLS outcome contract, migration v8) | `cb35775` | `35aa443` (D-048); D-049 `3ab179c` |
| WP-12-03 reopen (CAP-D2-112/118 armed) | `ece6684` | `21b0a15` → corrected `88a9ff7` |
| WP-12-17 (slice V1 wiring + gate) | `90f34e4` (wiring), `22f4128` (gate proof) | `88a9ff7` (correction restoring completed) → reopened by the hy4-review commit (§8) |
| WP-12-17 hy4 second review + R2-3 plan correction + 17 reopen | `a0626fd` | CHANGES-REQUESTED recorded; R2-1/R2-2 owner decision requested (§8a) |
| WP-12-17 D-050 corrective (R2-1/R2-2) + gate + hy4 APPROVED re-review + re-close | (this re-close commit) | D-050/D-051 rulings `b3b08c6`; corrective gate EXIT 0; 17 `completed` (§8b) |
| Savant-close report | `122402a` | — |
| D-045 roster / dispatch ledger | `dc30156`, `8670d8c`, `e07af54`, `32a1c2b` | — |
| D-046 TLS-gap ruling | `4ac106e` | — |

## 3. Bake-off per workpiece (D-045(4): Savant vs LongCat; D-042(4) fields)

Tokens/credits are **not exposed to the builder or the orchestrator by the harness**
for any subagent build; the only measured token figures are A1's session-level
numbers (D-044). "Review rounds" counts orchestrator review rounds (hy4 second
review noted separately). Reviewer route: the harness display varied across the
session (it showed the lead as `subq-savant-1.4` earlier and `glm-5.4` in
`list_agents`); the runtime context names the orchestrator `alibaba/qwen4-max`.
Recorded as the harness reports it.

| WP | Builder provider/model | Lineage / wall time | Reviewer | Rounds | Finish tier | Verification |
|---|---|---|---|---|---|---|
| A1 | subq/subq-savant-1.4 (session model — D-044 deviation) | 74.9 min; 1,765,828 fresh in + 26,360,192 cache-read + 109,206 out (session-level) | lead retrospective (qwen4-max) | 0 at build → 1 retrospective (remedied) | standard | contracts re-locked |
| 20 | subq/subq-savant-1.4 | single clean builder, ~31 min (09:09–09:40Z) | lead | 1 | standard | vitest 87/87; wire keys 15→17 |
| 19 | subq/subq-savant-1.4 | a ~50 min turn-end; b ~11 min died; c restart-orphan (0 output); **#3 ~33 min clean** (11:02–11:35Z) | lead (pre-review + final) | 1 | standard | Crawler 121/0, Geo 52/0, harness 67 OK |
| 01 | longcat/LongCat-2.5-Preview | a died; b restart-orphan after impl+tests; **#3 ~10 min fixes** (11:31–11:42Z) | lead | 1 | standard | 49/0; gov 802 PASS |
| 03 | longcat/LongCat-2.5-Preview | #1 died (TLS-gap finding → D-046); succ#1 0-output death; **#2 ~33 min clean** (11:45–12:18Z) | lead | 1 | standard | 61/0 + 1010/0; gov 803 PASS |
| 02 | longcat/LongCat-2.5-Preview | #1 died productive (~21 min, backend+tests); #2 died productive (enums + both surfaces); **lead takeover close** (D-047, no impl changes) | lead | 1 | standard | 98/0 + 1038/0; gov 817; frontend 35/35 |
| A2 | **lead-built** (orchestrator-tier serialized, qwen4-max) | ~59 min (15:27–16:26Z) | lead self-verify | n/a (amendment) | orchestrator | Contracts 92/0; Conformance 149/0 (8 skip); Fetching 179/0; Migrations 64/0 (3 skip); sln 0/0 |
| 03 reopen | **lead-built** (orchestrator continuation, qwen4-max) | this session | lead self-verify | n/a | orchestrator | Security 83/0; Audit 1060/0; Host 46/0; gov PASS; sln 0/0 |
| 17 | **lead-built** (orchestrator-tier wiring, qwen4-max) | wiring + gate (compacted turn) | lead first-review + gate; **hy4 second review** (§10.5) | 1 lead + 1 hy4 | orchestrator | gate: surfaces 4/4, robots traps pass, WiringGate 4/4 |

**Bake-off read (Savant vs LongCat, D-045):** Savant closed 2/2 (20 clean; 19 via
successor #3 after a model-side premature turn-end, a network death and a
restart-orphan). LongCat closed 3/3 but with **zero clean first-attempt
completions** — 01 and 03 needed successors, 02 needed a lead takeover. Both routes
finished at standard tier with 1 orchestrator review round each. **Crucially, the
failure classification (§3a) shows the deaths were network-side on BOTH routes**
(the owner's intermittent internet), not a LongCat model defect — so the raw
"LongCat instability" count overstates model risk. Savant's free preview ended
2026-12-13 (sunset honoured; both closed ~11:45Z, inside the window); LongCat is
primary standard-tier builder from 2026-12-14 (D-045(3)).

## 3a. Failure classification — network-side vs model-side (owner request)

Source: the harness session logs (`~/.dsh/sessions/--E-Crawlforge--/<id>/session.v4.jsonl.zstd`,
decoded with Python 3.14 `compression.zstd`). Each builder's terminal `turn/end`
reason and every `assistant/attempt` finish-error / `llm/retry` failure were read.
Times below are **SAST (UTC+2)**. The harness retry policy for every builder was
`maxRetries 5`, retryable codes `[EMPTY_RESPONSE, RATE_LIMIT, SERVER, TIMEOUT,
TRANSPORT]`, backoff 500 ms → 10 s cap, jitter 0.1. A death = the 5 retries
exhausted and `turn/end` carried `kind: error`.

**LongCat builders (`longcat/LongCat-2.5-Preview`):**

| WP / attempt | Session | Window (SAST) | Terminal state | Error from log | Class |
|---|---|---|---|---|---|
| 01 #1 | `307cd081` | 11:13:21–11:39:51 | turn/end **error** | `Connection error.` code **TRANSPORT** ×11 (5 retries exhausted) | **Network** |
| 01 #2 | `9dab9b63` | 11:49:23–12:26:30 | **no turn/end** (orphan) | TIMEOUT ×6 + TRANSPORT ×2; cut by the harness restart | **Infra (restart)**; network errors present |
| 01 #3 | `47c9fe29` | 13:31:43–13:44:10 | **completed** | none | clean (fixed 6 inherited test failures) |
| 03 #1 | `2815c9ad` | 11:13:21–11:39:23 | turn/end **error** | `Connection error.` **TRANSPORT** ×11 | **Network** (sent the TLS-gap finding → D-046 before the drop) |
| 03 succ #1 | `2bf16b8b` | 13:02:26–13:08:40 | turn/end **error** | `Connection error.` **TRANSPORT** ×11 | **Network** (~6 min, 65 tool calls; "zero-output" = no closing report, not zero work) |
| 03 #2 | `2c8ea59d` | 13:45:06–14:18:41 | **completed** | none | clean |
| 02 #1 | `dd1d2958` | 14:22:57–14:44:33 | turn/end **error** | `Connection error.` **TRANSPORT** ×13 | **Network** (productive: backend + 3 test files landed) |
| 02 #2 | `f0b829da` | 14:46:36–15:35:38 | turn/end **error** | `Connection error.` **TRANSPORT** ×17 | **Network** (productive: enum fix + both surfaces + handoff landed) → lead takeover (D-047) |

**Savant builders running concurrently (`subq/subq-savant-1.4`) — did they see network errors? YES:**

| WP / attempt | Session | Window (SAST) | Terminal state | Error from log | Class |
|---|---|---|---|---|---|
| 20 | `268f3a59` | 11:12:32–11:43:03 | **completed** | TRANSPORT ×4 (recovered) | clean; transient network errors |
| 19 a | `4bf83346` | 11:12:32–11:59:55 | turn/end **completed** | TRANSPORT ×4 (recovered) | **Model-side premature turn-end** — finished its turn but left 2 compile breaks + no closing report (not a network death) |
| 19 b | `b797b060` | 12:02:06–12:13:59 | turn/end **error** | `Connection error.` **TRANSPORT** ×11 | **Network death** (same signature as LongCat) |
| 19 c | `2144d6f1` | 12:24:33–12:26:46 | **no turn/end** (orphan) | none | **Infra (harness restart ~12:25 SAST)** |
| 19 #3 | `95a53aef` | 13:02:26–13:38:48 | **completed** | TRANSPORT ×2 (recovered) | clean |

**Orchestrator (lead) session itself:** 10:08:09–20:00:56 SAST, `completed`,
**TRANSPORT ×98 + TIMEOUT ×10** — all recovered by retries. The owner's
intermittent internet is confirmed across the whole day and **both routes**.

**Classification verdict:**
- **Every LongCat builder death was network-side** — `Connection error.` /
  `TRANSPORT` after the 5-retry policy exhausted. **None** was a model-side death
  (no malformed-tool-call or ignored-instruction termination). 01 #2 was a
  harness-restart orphan (infrastructure), with TIMEOUT/TRANSPORT errors present.
- **Savant was hit by the same network**: 19 b died network-side with the identical
  TRANSPORT signature; 20 / 19 a / 19 #3 each recovered from 2–4 transient
  TRANSPORT errors; 19 c was a restart-orphan. The only **model-side** failure in
  the wave was Savant 19 a's *premature turn-end* (incomplete work, not a drop).
- Model-side **edit-quality** issues existed only in *inherited partial work*
  (01 #2's 6 test failures — 2 impl bugs + 4 test corrections; 03 #1's 3 compile
  breaks the lead unblocked). These did **not** cause any death; the deaths were
  all connection drops.
- **Bake-off correction:** the V1 "LongCat instability" was predominantly the
  **shared intermittent network**, not model incompetence. LongCat's windows
  coincided with longer drops (11–17 TRANSPORT failures, retries exhausted) while
  Savant's completions rode out shorter ones (2–4, recovered). Both routes closed
  all their workpieces via successors / lead takeover. This materially softens the
  D-045 bake-off judgement against LongCat and is the basis for the V2 parallelism
  proposal (§10).

## 4. WP-12-17 slice-gate evidence (done_when proven, 22f4128)

Real app + fixture + CDP UI walker, built frontend (handoff §2):
- `--mode http --traps robots-blocked,orphan --surfaces UI-04,UI-12,UI-13,UI-16`:
  UI walker `reachable_and_functional: 4`, acceptance `pass 2 / fail 0`, `nonGet == []`, EXIT 0.
- `--traps robots-duplicate-group`: pass 1 / fail 0, `nonGet == []`, EXIT 0.
- `--traps robots-503-control --robots-503`: pass 1 / fail 0, `nonGet == []`, EXIT 0
  (Critical unreachable finding + last-good/run-without state + sitemap fallback + safety assertion).
- D-039 WiringGate 4/4 (6 fixed Performance entries deleted; 3 gaps accepted with reasons).
- **`--tls` mixed-content run DEFERRED**: no fixture cert/key material in this
  environment (only a certificate, no private key, can be exported). This is the
  WP-12-03/A2 TLS follow-up, not a V1W slice-gate blocker. The 03 reopen (ece6684)
  armed the cert/TLS evaluators + added the engine AnalyzeTransport call site AFTER
  the gate run; it is regression-verified (Security 83/0, Audit 1060/0, Host 46/0).
  Its live `--tls` proof remains deferred with the cert/key material.

Non-blocking follow-up wiring notes (handoff §3, for later slices / 03 reopen):
RunWithoutRobotsRules snapshot marker; robots-artifact persistence (blocked on the
WP-12-19 robots body); cookie adapter (jar→analyze per-run state); accessibility
rendered-style supply + rule-set config path; delete SecurityFindingPersistence
(lead ruling); browser-UA diagnostic probe; the `--tls` run.

## 5. Escalations (session-wide)

1. **LongCat route instability** — deaths: 01a, 03a (after the verified TLS-gap
   finding → D-046), 03b (~18 min, 0 output), 02a (~21 min productive), 02b
   (productive: enums + both surfaces); restart-orphan: 01b. Staggered re-dispatches
   per owner instruction (one LongCat stream, no retry loops). All 3 workpieces
   closed via successor or lead takeover. 02 closed by **owner-requested lead
   takeover** (D-047).
2. **Savant 19 lineage** — a turn-end (~50 min, incomplete), b death (~11 min after
   compile fixes), c restart-orphan (0 output); #3 clean.
3. **Harness restarts orphaned running children without death notifications**
   (GUI port 58174→61108→60242); detected via process check + file timestamps;
   §10.4 reset/re-dispatch with inherited partial files.
4. **Sandbox obj/bin ACL denials** (early session) → per-agent scratch-tree
   adaptations; owner switched the session to **full file access ~11:25Z**, after
   which canonical builds work (lead spot re-runs use canonical paths).
5. **D-046 (owner ruling)** — TLS-outcome contract gap → serialized WP-12-A2
   (migration v8) after the V1 builds close; 03 delivered 6/8 then reopened.
6. **Lead compile unblock in 03 territory** (`980f726` + `5bf3d0c`) — three mid-edit
   syntax repairs in inherited Security code so the tree builds; no design changes.
7. **Ledger correction (this session)** — an interim edit (`21b0a15`) mistakenly
   reverted 17 to in_progress off a stale pre-gate handoff reading; corrected
   (`88a9ff7`) restoring completed (the 22f4128 gate proof stands). Recorded for honesty.
8. **D-049 gate tooling observations (Tier 2)** — gate `dotnet` must run from
   `E:\Crawlforge\app` (repo root picks the forbidden .NET 11 preview); conformance
   `captured/*.json` + `TRACEABILITY.md` churn on every run (volatile/CRLF-only) and
   are restored, not committed.
9. **D-047 Tier-2 observations** — grid-bench harness stale Nov-14 host pin (passes
   7/7 with a fresh binary); queryBuilder depth-cap load flake (8/8 isolated).

## 6. LongCat pack usage

The harness does not expose per-child token/credit usage to the orchestrator.
D-044/D-045 baseline: **~45.6M tokens, expires 2026-12-28** (direct `longcat`
endpoint, `LONGCAT_API_KEY`; not the Alibaba/Tencent plans). No rate-limit error
text surfaced from any child (deaths arrived without closing messages). Pack
consumption this session cannot be quantified from the harness; the owner may
re-check the LongCat balance directly.

## 7. D-042(5) cost gate — before any V2 dispatch

**Per-model cost / review-round table (V1):** see §3. Measured token rates are
unavailable per child (harness does not expose them); the only measured figures are
A1's session-level tokens (D-044). Savant ran on its **free preview last day**
(19/20 cost $0; paid rate $0.10/$0.50 per Mtok in/out was not used — sunset honoured).
LongCat drew on its **prepaid pack** (per-child usage not exposed). Orchestrator
builds (A2, 03 reopen, 17) and all reviews ran on the **Alibaba** route (qwen4-max);
the hy4 second review on 17 ran on the **Tencent** route.

**Alibaba / Tencent month-to-date plan usage (last known, D-043 2026-12-12):**
- Alibaba: **72% used**, ~22,500 of 80,000 left; resets 2026-12-29; plan ends 2026-12-28.
- Tencent: **39% used**, ~1,580 of 2,600 points left; plan ends 2027-01-01.
Live MTD usage is **not exposed to the orchestrator by the harness**; these are the
last recorded figures (D-043). The owner may re-check live balances before V2.

**V2 estimate (provisional — measured token rates unavailable):** V2 is 9 workpieces
(04 link-graph/equity, 05 templates/segments/custom-rules, 06 n-grams/embeddings/
scoping, 07 custom-extraction/search/snippets, 08 WAF specialist, 09 scoring/
comparison, 11 log-analyzer/GEO, 15 visualization window, 18 V2W wiring). These are
larger and more cross-cutting than the V1 single-layer engine completions. On the
V1 wall-time/review-round pattern (≈30–75 min per workpiece, 1 review round, with
LongCat successor/takeover overhead), V2 will likely need **more orchestrator review
and wiring effort** and should budget for the LongCat instability seen in V1. A
token-denominated estimate cannot be given honestly without per-child usage; the
owner is asked to confirm the **V2 roster** and **whether V2 runs this month**
(D-042(5)) before any V2 dispatch. From 2026-12-14 LongCat is primary standard-tier;
Tencent models are overflow/escalation only (D-045(3)).

## 8. Hy4 second review (WP-12-17, §10.5) — **CHANGES-REQUESTED**

Reviewer `tencent/hy4` (subagent `fb826d91`), read-only, ~20:05 SAST. Reviewed
`90f34e4` (wiring) + `ece6684` (03 reopen). **Verdict: CHANGES-REQUESTED** — two
major items at the *edges* of the V1W obligations; **the proven V1W slice-gate
evidence itself stands** (hy4 did not re-run the fixture harness).

**Spot re-runs (from `app/`, SDK 10.0.404, `CF_AGENT_ID=cf-wp-12-17-review`):**
`dotnet --version` → 10.0.404; Host.Tests **46/0** EXIT 0 (55 s); Audit.Tests
`~Security` **83/0** EXIT 0 (2 s). No environment failures.

**Check-by-check:** ownership PASS (with R2-3); **F5 PASS**
(`indexability.robots-unreachable`, Error, priority 95); catalog seeds PASS (8
security + 13 performance, priorities exact); robots §4.4.1 core PASS (R2-2/R2-4
findings); TLS §5.4/A2 §3 PASS (R2-5); security site pass PASS (shared
FindingEmitter, once per audit); CAP-C-082 metrics PASS (shared singleton/cache, no
double lab measurement); start-wire literal routing PASS but **R2-1** on the
capability; D-039 WiringGate PASS (6 deletions truly fixed, 3 accepted reasons
verified against code, last-good a real documented deferred gap); **reopen
interaction PASS all subpoints** (failure-isolated, fact-driven, cannot regress the
gate-proven paths).

| id | sev | what (file:line in the review record) | fix |
|---|---|---|---|
| **R2-1** | **major** | Start-wire wired but **inert**: both call sites pass `DEFAULT_LIST_MODE`; engine never reads `AuditSnapshotDocument.ListBounded`, hardcodes `ListOnly`/`allowDiscovery:false` (`AuditExecutionEngine.cs:989-1027`); **CAP-A-X05 list-bounded end-to-end NOT delivered** (deliverable :1390; arch §10.2). | Lift UI-04 `ListModeFormValue` into the start path; engine reads the snapshot marker → `allowDiscovery:true`/`ListBounded`; add the §3.2 list-only/list-bounded UI-walk proof to the gate. |
| **R2-2** | **major** | `skip-host` + unreachable robots still permits **sitemap-phase probes/fetches** of the host (`SitemapDiscoverer.cs:86-87`, `SitemapIngestor.cs:101-118`) before the crawl loop; strict "host not crawled" (§4.4.1) not fully honored; skip-host control never gate-run (503 control ran crawl-and-flag only). | Skip sitemap discovery/ingestion for origins with `decision.MayCrawl==false`; add a `--robots-503` skip-host control asserting no host fetches. |
| R2-3 | minor | Ledger contradiction: `UrlDetailPanel.tsx` UI-13 mount assigned to 17 by A2 but absent from `owned_paths` / V1W seam owner `n/a`. | **CORRECTED this commit** (orchestrator plan correction): path added to `owned_paths`, V1W `surfaces_url_detail_panel: "WP-12-17"`. |
| R2-4 | minor | `RunWithoutRobotsRules` snapshot marker never written; gate "run-without state" proven via finding evidence only (handoff §2 overstates "last-good/run-without"). | Write the marker when `decision.RunWithoutRobotsRules`; assert on the real detail route, or keep as tracked follow-up (handoff §3.1). |
| R2-5 | minor | TLS failure-row uses `entry.Url` (source), not the failed redirect hop (`AuditExecutionEngine.cs:1404-1406`); a redirect-target handshake failure can persist the source's stale success (silence, not an invented verdict). | Use the failed hop URL (`chain.Last().ToUrl`) / carry it on the exception, or document the limitation. |
| R2-6 | note | Catalog `DefaultSeverity` (Warning) differs from producers for `security.certificate` (Error/Notice) + 2 notice-only performance keys. Metadata-only (emitter persists `draft.Severity`). | Align seeds with producers or make the metadata-vs-draft rule explicit. |
| R2-7 | note | `LabVitalsSampleCache` "cleared between audits" has no `Clear()` call site; singleton grows (keyed `(auditId,urlId)`, no contamination / no double measurement). | Add an audit-start `Clear()` hook or record as a bounded limitation. |

**hy4 overall:** a careful, well-documented wiring checkpoint — every registration,
catalog seed, robots/last-good/sitemap-fallback path, TLS capture+persistence,
UI-16/UI-13 mount, security site pass and CAP-C-082 metric path genuinely wired;
F5 satisfied; D-039 ratchet honest; the `ece6684` reopen clean and non-regressing.
The two majors sit at the obligations' edges, not the gate-proven core. Recommends
recording R2-1/R2-2 as owned follow-ups **or a narrow corrective commit** before
closing the V1W ledger; the fixture-gate evidence remains valid.

### 8a. Corrective items + owner decision (V1W not cleanly closed)

Per the CHANGES-REQUESTED verdict, **WP-12-17 is reopened to `in_progress`** in the
ledger (the gate-proven core stands; R2-1/R2-2 are blocking deliverable-edge gaps).
Index now **40 completed / 27 pending / 1 in_progress**. R2-3 (orchestrator-owned
plan correction) is **done**; R2-4…R2-7 are tracked minor/note follow-ups.

**Owner decision (D-050, 2026-12-13):** the owner authorized the **narrow
lead-built corrective** for R2-1 (engine reads `ListBounded`; CAP-A-X05 end to
end) and R2-2 (skip-host blocks all fetches to the host, including sitemap-phase
fetches, until robots.txt recovers). The fixture-gate re-run must include the
skip-host control and a list-bounded run with `nonGet == []`; hy4 re-reviews the
fix; R2-4…R2-7 stay tracked; 17 re-closes only when the gate AND the re-review
pass. Recorded as a same-day ruling (`b3b08c6`).

### 8b. Corrective built + gate evidence (D-050)

The lead built the corrective (orchestrator-tier wiring, D-047 takeover
authority). Changes (working tree, pending the re-close commit):

- **R2-1 engine read** — `AuditExecutionEngine.ReadListBoundedMarkerAsync` reads
  `AuditSnapshotDocument.ListBounded` from the audit snapshot; the list-mode
  block selects `ListBounded`/`allowDiscovery:true` when set (was hardcoded
  `ListOnly`/`false`). **Race-free persist**: `IListAuditStartPort.StartListAuditAsync`
  gains an additive `listBounded` flag persisted into the START-TIME snapshot
  before the engine loop runs (the REST post-start rewrite stays, idempotent).
- **R2-1 frontend lift** — `ConfigurationsList` "Save & start audit" affordance
  passes the LIVE `ListModeFormValue`; `ConfigurationsView` builds the start wire
  from it (`buildAuditStartRequest`), so list-bounded is reachable end to end.
  `owned_paths` granted `ProjectViews.tsx` + `ConfigurationsList.tsx` (D-050 note).
- **R2-2** — `SkipHostSitemapFetchGuard` (delegating `IHttpFetcher`) refuses every
  sitemap-phase fetch to a `MayCrawl==false` host (`RobotsBlocked` diagnostic, no
  outbound request); the sitemap block wraps the ingestor fetcher when any host
  is blocked. Closes the `/sitemap.xml` + `/sitemap_index.xml` probes, configured
  seeds and sitemap-document expansion against a blocked host.

**Verification (SDK 10.0.404 from `app/`):**

- `dotnet build CrawlForge.sln`: 0 warnings / 0 errors.
- `CrawlForge.Api.Tests`: 282 / 0. `CrawlForge.Host.Tests`: 46 / 0 **plus 2 new
  corrective tests** (`Wp1217CorrectiveTests`): the marker read resolves
  true/false/absent/malformed; the start port persists the marker into the
  start-time snapshot and a list-bounded audit crawls only on-list seeds while
  recording off-list link edges.
- Frontend `npm run typecheck`: pass. (Two **pre-existing** vitest failures are
  unrelated to this corrective — `vocabulary.test.ts` finding-key count 70→78
  catalog drift and the `scroll.benchmark` real-browser suite; neither file nor
  its dependencies are in the corrective diff.)
- Governance analyzer `--fail-on-violation`: PASS (0 violations).
  `check_buildplan.py`: PASS (68 workpieces, no ownership overlaps).
- **Corrective fixture gate** `run_wp1217_corrective_gate.py` (real app + fixture,
  `results/wp1217-20261213-212416/`), **EXIT 0**, all controls PASS, `nonGet == []`:

| Control | Audit | Result |
|---|---|---|
| skip-host (robots 503) | 60 | **PASS** — `fetched == 0`, no successful page, `/pages/orphan.html` never crawled (sitemap phase blocked), Critical `indexability.robots-unreachable` finding, `nonGet == []` |
| list-bounded (`listBounded:true`) | 61 | **PASS** — only on-list seed `/` crawled (`fetched == 1`), 28 off-list link edges recorded (discovery enabled), `nonGet == []` |
| list-only contrast | 62 | **PASS** — only on-list seed `/` crawled, `nonGet == []` |

**hy4 re-review (tencent/hy4, subagent 22a3ef83, 2026-12-14): APPROVED.** R2-1
and R2-2 resolved end to end; **no blocking findings**. hy4 independently
re-ran the full spot-check suite (build 0/0; Host 48/0 incl. the 2 corrective
tests; Api 282/0; ContractConformance 149/0/8 skipped; governance PASS;
check_buildplan PASS; typecheck exit 0) and a **fresh corrective gate** (EXIT 0,
`results/wp1217-20261214-094226/`, audits 63/64/65) reproducing the captured
results exactly. Non-blocking notes: **N-1** (skip-host control sensitivity —
sitemap probes are GETs, so `fetched==0` alone would not catch a removed guard)
and **N-3** (a doc-only comment crediting the controller for the race-free
persist) were **addressed** in the re-close commit: the gate now also asserts the
crawled inventory holds no sitemap-seeded URL row, and the engine comment credits
`StartCoreAsync`. The strengthened gate re-ran EXIT 0
(`results/wp1217-20261214-095535/`, audits 66/67/68). **N-2** (a future behavioral
assertion persisting the gate skip reason/policy mode — link edges are
unconditional so counts alone cannot distinguish ListBounded from ListOnly; the
reflection marker test + race-free persist + code path are the definitive proof)
and **N-4** (surface `audits.start` errors in the ConfigurationsView UX) are
tracked notes. R2-4…R2-7 remain tracked minor/note follow-ups (§8), unchanged.

**WP-12-17 RE-CLOSED** (`completed`, `completed_at 2026-12-14T07:55:35Z`) on the
corrective gate + hy4 APPROVED re-review (D-050). Index restored to
**41 completed / 27 pending / 0 in_progress**; check_buildplan + check_traceability
PASS. V2 dispatch (D-051 roster confirmed, committed `b3b08c6`) is now unblocked.

## 9. Housekeeping (owner request)

The three untracked builder scratch trees were **disposable** (CF_AGENT_ID-scoped
`obj`/`bin`/`runner`/`tmp` redirects plus a scratch runner project; never committed,
confirmed against the session scratch inventory):

| Folder | Size | Action |
|---|---|---|
| `artifacts-cf-wp-12-01/` | 684 files, ~164 MB | **removed** |
| `artifacts-cf-wp-12-19/` | 1780 files, ~1.05 GB | **removed** |
| `runner-cf-wp-12-19/` | 15 files, ~385 KB | **removed** |

Because builders **recreate** these every dispatch, I also added `.gitignore`
patterns so future scratch stays untracked and out of `git status`:
`artifacts-cf-wp-*/`, `runner-cf-wp-*/`, and `.serena/` (Serena MCP tooling cache).
**Both** actions taken: deleted the current disposable trees (~1.2 GB freed) and
gitignored the pattern for recreation. Verified each resolved path was under
`E:\Crawlforge` and untracked (`git ls-files` empty) before removal. `git status`
is now clean apart from the report and the `.gitignore` edit.

## 10. V2 roster proposal + parallelism (FOR OWNER CONFIRMATION — not dispatched)

**Do not dispatch V2 until the owner confirms this roster** (D-042(5) cost gate).
Basis: the §3a classification (network is the dominant, shared risk on both routes)
and the §7 cost gate.

### Proposed routing (D-045(3): LongCat primary standard-tier from 2026-12-14)

| V2 workpiece | Tier | Proposed builder | Review |
|---|---|---|---|
| 04 link-graph / DOM-zones / weighted equity | standard | LongCat | lead; hy4 if fails once |
| 05 templates / segments / custom rules | standard | LongCat | lead; hy4 if fails once |
| 06 n-grams / embeddings / content scoping | standard | LongCat | lead; hy4 if fails once |
| 07 custom extraction / search / JS snippets | standard | LongCat | lead |
| 08 WAF specialist surface data | standard | LongCat | lead |
| 09 scoring / comparison | standard | LongCat | lead; hy4 if fails once |
| 11 log-analyzer / GEO | standard | LongCat | lead |
| 15 visualization window (UI-14) | standard | LongCat | lead |
| 18 slice V2 wiring (V2W gate) | **orchestrator** | **lead (qwen4-max)** | lead + **hy4 second review** (§10.5 wiring) |
| any serialized V2 contract amendment | orchestrator | lead (qwen4-max) | lead self-verify + re-lock |

- **Savant is unavailable for V2** (free preview sunset 2026-12-13; not renewed).
- **Tencent overflow/escalation only** (D-045(3)): `mimo-v2.6-flash` /
  `deepseek-flash` / `glm-5.3-flash` if LongCat rate-limits, or after two failed
  reviews; any tier exception goes to the owner. `hy4` is the standing second
  reviewer on wiring + failed-once workpieces.
- The V1 lead-takeover escape hatch (D-047) remains available for a productive
  builder death whose implementation is already complete.

### Proposed parallelism (limits damage from a network drop)

A connection drop hits **every** concurrent builder (shared internet), so
parallelism cannot reduce how many are hit — it reduces the **blast radius per
drop** and the orchestrator's recovery load. Given today's intermittent link:

- **Default: 1 builder at a time (serial)** for the large, cross-cutting engine
  workpieces (04, 05, 06, 09). A drop then leaves one partial tree for one
  successor to inherit — the pattern that closed every V1 workpiece.
- **At most 2 concurrent** only for genuinely independent, smaller workpieces with
  disjoint `owned_paths` and no shared contract (e.g. 07 + 08, or 11 + 15), and
  only when the owner's connection is stable.
- **Mitigations at any parallelism:** (a) builders land incrementally and send a
  progress message before a turn ends, so a drop inherits partial files; (b)
  staggered re-dispatch, no retry loops (owner instruction); (c) the orchestrator
  pre-stages handoffs + verification baselines so successors finish fast; (d)
  **propose** raising the harness TRANSPORT retry budget / backoff for the
  intermittent link (a harness-config decision for the owner — not changed here);
  (e) keep the lead-takeover close for productive deaths.

### Cost-gate linkage (§7)

Alibaba ~72% used (~22,500 of 80,000 left; resets 2026-12-29; ends 2026-12-28);
Tencent ~39% used (~1,580 of 2,600 points; ends 2027-01-01) — last known D-043
(2026-12-12); live MTD not exposed to the orchestrator. V2 is larger and more
cross-cutting than V1; expect **more orchestrator review + wiring effort**. A
token-denominated V2 estimate cannot be given honestly (per-child usage not
exposed); on the V1 wall-time pattern (≈30–75 min/workpiece plus successor
overhead), V2's 8 builds + wiring plausibly needs ≈1.5–2× V1 orchestrator effort.
**Owner to confirm:** the roster above, the parallelism level (recommend serial
default), whether V2 runs this month, and any Tencent overflow / retry-budget
change. **No V2 dispatch until confirmed.**
