# Job 5 — Corrective: mixed-definition export deserialization (LongCat)

**Outcome:** exporting a dataset with mixed custom definitions (extraction + search items + snippets) no longer silently returns an empty list; configured types/order are preserved. No NEW contract — fix the reader to match the shape the producer already emits.

**Files you may change (locate by name under `app/src`, confirm the cited lines, edit ONLY these):** `ExportDatasetReader.cs` (deserialization `:663-682`; observed-name recovery `:466-473`) and `extractionPayload.ts` (emits an object when search items/snippets exist, `:435-444`); plus their focused tests (`app/tests/...ExportDataset...` and the frontend extraction payload test). Nothing else.

**Confirmed facts (scout-confirmed, `coordination/2026-12-23-astra-extras-confirmed.md` item 4):** `extractionPayload.ts:435-444` emits an OBJECT when search items/snippets exist; `ExportDatasetReader.cs:663-682` deserializes only `List<CustomExtractionRule>` and returns `[]` on `JsonException`; the observed-name recovery at `:466-473` does not preserve configured types/order.

**Build:** make the reader handle the mixed object shape (extraction rules + search items + snippets), preserving configured types and order; remove the silent `[]` fallback on `JsonException` (surface a real error or correctly parse). Keep the producer and reader shapes consistent. If the correct fix requires a wire-shape CHANGE (not just reading the existing shape), STOP and report — that needs a CR, do not invent one.

**Tests:** real-producer→real-consumer conformance: a mixed-definition dataset round-trips through the real producer output into the real reader, preserving types/order; a malformed payload surfaces an error, not silent empty.

**Verify:** focused backend test + frontend build + scoped vitest, exit 0. `CF_AGENT_ID=cf-corrective-export`; port-47312 guard.

**Finish check:** mixed export round-trips correctly; no silent empty. Checkpoint-commit (subject `WP-12-CORR Export ...` — use the corrective workpiece ID once assigned, else `Corrective export`, only your files, trailer). Progress note `audit-work/progress/corrective-export-progress.md`.

**Stop rule (D-072):** fault outside these files, or a needed contract change → stop + report file:line; never cover with wording.

**Report ≤150 words:** fix, tests, commit hash, blockers.
