# 26 — WP-12-12 / D-073: choose a recorded visit

Use the queue’s common packet and frontend slot. Create only `app/src/frontend/src/surfaces/martech/ConsentVisitSelector.tsx` and `app/tests/frontend/martech/consentVisitSelector.test.tsx`.

`AnalyticsTaggingSurface.tsx:158–164` shows aggregate counts; :176–199 shows actual request addresses. Neither identifies the selected visit. Leave both intact. Use existing `ConsentStateWire` (`contracts/api/vocabulary.ts:144`), not a shadow analytics DTO. Build a small accessible controlled selector for the recorded options with interaction outcomes and a pure default-selection helper. Parent will supply a single selected state for the entire panel on URL change. No route or timeline parsing here.

Test via real keyboard-accessible controls: none preferred even when last, no invented none when absent, empty → no recorded visit, lone visit labelled, switch returns the exact token, applied labels and failed/unknown attempt labels per CR-035 §1. Rerender on a different URL with missing previous state: no stale success, no automatic substitution of evidence. Never infer state from commands. Report how parent must reset selection and bind the whole visit. Finish with passing common checks, not a mount claim.
