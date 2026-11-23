# Harness fixes made during the gate rehearsal (2026-11-23)

Scope sanctioned by the brief: "If the harness itself has a bug that blocks a run (not a product
defect), you may make a minimal fix in `app\tests\fixture-acceptance\` only, and record it with the
reason." Three minimal fixes were made. They are **test-infrastructure only** — no product code was
changed. The exact diffs are in `harness-fixes.diff` (this folder). These harness edits are left in
the working tree (the brief authorizes committing only the report folder); the owner may commit them
separately. All 39 harness self-tests pass after the changes (`python -m unittest discover -s tests`).

## Fix 1 — `harness/audits.py` `rendering_inertness`: false-positive inertness veto

- **Symptom (blocking):** the first js run (audit 43) rendered 84/85 HTML pages, discovered
  `/pages/js-only-target.html` by render, and measured `/pages/js-content.html` at 202 words, yet the
  harness marked the whole run `rendering_inert` and gated **every** js trap to `not_testable`.
- **Cause:** `inert = rendering_enabled and (len(no_tree) > 0 or not js_target_present)`. A single
  per-page "no rendered tree is available" notice (the `accessibility.color-contrast` skip on the
  live-websocket page `/live/odds.html`, which kept its raw capture under §5.6.2 failure isolation)
  vetoed the entire run.
- **Fix:** the render-only target is reachable ONLY through a rendered tree (not raw-linked, not in
  the fixture sitemap), so its presence is definitive proof rendering ran. Changed to
  `inert = rendering_enabled and not js_target_present`. The `no_tree` count and word count stay in
  the evidence string; per-trap evaluators still measure analysis quality on their own merits, so a
  genuinely inert build (target absent) is still detected.
- **Reason it is a harness bug, not a product defect:** failure isolation of one page is spec-correct
  (§5.6.2); the heuristic conflated a per-page skip with global inertness.

## Fix 2 — `run_fixture_acceptance.py` `ui_capture_mode_audit`: seed the undiscoverable SPA soft-404 route

- **Symptom (blocking):** `soft-404-client-route` (`/spa/does-not-exist`) could never be exercised —
  the URL is an unknown SPA route, not raw-linked, not a click-discovery `data-route`, and not in the
  fixture sitemap, so normal crawl discovery never reaches it (it was absent from audits 43/44).
- **Fix:** when `soft-404-client-route` is selected, add `http://127.0.0.1:47311/spa/does-not-exist`
  to the configuration `startUrls` via the same subset REST PUT already used for limit-bounding, and
  record it in `ui-capture-<mode>.json` (`spa_soft404_seed`).
- **Reason it is legitimate test setup, not state-seeding:** a crawl seed is a normal configuration
  input (exactly like the harness's existing REST limit-bounding). It does not patch the product DB or
  fake findings. With the seed, audit 44 crawled and rendered the route and classified it soft-404
  from the rendered document (pass).

## Fix 3 — `harness/verdicts.py` `t_late_meta_change`: canonical-delta rule key

- **Symptom (blocking):** dual run (audit 45) measured `late-meta-change` as `partial` with
  `canonical-delta=MISSING`, although the product emitted the canonical change correctly.
- **Cause:** the probe matched only `render.metadata-delta` for the canonical field. WP-10-A1 locks a
  **dedicated** key `render.canonical-delta` (`FindingRuleKeys.RenderCanonicalDelta`), and
  `ResponseRenderedComparer` emits the canonical change under it (field=canonical,
  renderedValue=/pages/late-meta-other.html, Error). `render.metadata-delta` carries other metadata.
- **Fix:** accept `render.canonical-delta` OR `render.metadata-delta`; the unchanged
  `field==canonical` + `late-meta-other` rendered-value assertion still guards correctness. Audit 46
  then measured `late-meta-change` pass (title + canonical + critical rendered-only noindex).
- **Reason it is a harness bug, not a product defect:** the product conforms to the locked contract
  key; the harness probed the wrong key. Spec §7.18 mandates a high-severity canonical finding but no
  specific key name, so this is not a spec conflict.

## Harness observations (NOT fixed — documented for the owner)

- `harness/ui_walker.py` `ui_12_category_probe` under-waits (1200 ms) on the virtualized issue grid and
  counts rows via `issues-suppress-/issues-unsuppress-` testids that only render when a projectId is
  present. On the phase-09 regression it reported `needle_present=false / row_count=0` for Images and
  Internationalization even though the rows render. A manual CDP probe (2800 ms wait, `data-cf-row`
  cell selector) confirms missing-alt under Images (5 rows) and hreflang-no-return under
  Internationalization (2 rows) — see `ui-walk/ui-walk-results.json` and screenshots. Recommended:
  raise the wait and count grid rows, not suppression buttons.
- `harness/ui_walker.py` `ui_11` `category_scores` returned `{}` on the same under-wait; the manual
  probe confirms all category score rows (incl. Images / Security & protocol / Internationalization)
  render with readable labels.