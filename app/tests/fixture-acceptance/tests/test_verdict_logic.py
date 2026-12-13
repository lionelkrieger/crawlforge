"""Verdict-logic self-tests: the evaluator must MEASURE probe-shaped data and
reproduce probe-2's verdict semantics (4 pass / 5 partial / 10 fail /
12 not_testable over the ORIGINAL 31-trap set in http AND js), and must flip
verdicts when the measured evidence changes (proving nothing is hardcoded).

D-044 (6): traps added after probe-2 that have no evaluator yet (the CR-032 /
D-041 ruling (6) cases robots-duplicate-group and robots-503-control, landed
in WP-12-A1 commit 5e5f602) report not_testable until WP-12-19 lands their
evaluators. Expected counts are DERIVED from the live trap document and the
evaluator registry, never hardcoded totals; the workpiece that adds an
evaluator must also extend the synthetic probe data and these self-tests."""

import json
import unittest
from pathlib import Path

from harness.verdicts import evaluate_matrix, count_verdicts, merge_audit_data, EVALUATORS
from tests.synthetic import build_data, build_ctx, BASE, _f

EXPECTED_PATH = Path(__file__).resolve().parents[2] / "fixture-site" / "expected-results.json"
TRAPS = json.loads(EXPECTED_PATH.read_text(encoding="utf-8"))["traps"]

# Historical probe-2 baseline over the ORIGINAL 31-trap set (frozen measurement).
PROBE2_COUNTS = {"pass": 4, "partial": 5, "fail": 10, "not_testable": 12}
# Traps with no evaluator yet: each reports not_testable ("no expectation
# logic") until its owning workpiece lands the evaluator (D-044 (6): WP-12-19
# owns the robots-duplicate-group / robots-503-control evaluators).
UNEVALUATED_TRAPS = [t["id"] for t in TRAPS if t["id"] not in EVALUATORS]
# Baseline verdict of a post-probe-2 trap on probe-2-shaped synthetic data:
# the CR-032 duplicate-group pages are absent from that data (fail), and the
# 503 control is inactive without --robots-503 (not_testable). Derived from
# the live trap document + registry, never a hardcoded total.
POST_PROBE2_BASELINE = {
    "robots-duplicate-group": "fail",
    "robots-503-control": "not_testable",
}


def expected_probe2_counts() -> dict:
    counts = dict(PROBE2_COUNTS, not_testable=PROBE2_COUNTS["not_testable"] + len(UNEVALUATED_TRAPS))
    for tid, verdict in POST_PROBE2_BASELINE.items():
        if tid not in UNEVALUATED_TRAPS:
            counts[verdict] += 1
    return counts


PROBE2_EXPECTED_COUNTS = expected_probe2_counts()
PROBE2_RESULTS = {
    "noindex": "pass", "canonical-conflict": "pass", "soft-404-server": "pass", "missing-alt": "pass",
    "redirect-chain": "partial", "redirect-loop": "partial", "robots-blocked": "partial",
    "broken-links": "partial", "duplicate-titles": "partial",
    "orphan": "fail", "postback-links": "fail", "cookieless-session": "fail", "large-viewstate": "fail",
    "crawler-trap-filter": "fail", "crawler-trap-calendar": "fail", "cookie-gate": "fail",
    "structured-data-errors": "fail", "hreflang-no-return": "fail", "thin-page": "fail",
}


class VerdictLogicTests(unittest.TestCase):
    def test_http_matrix_reproduces_probe2(self):
        data = build_data()
        verdicts = evaluate_matrix(TRAPS, "http", build_ctx("http"), data)
        self.assertEqual(count_verdicts(verdicts), PROBE2_EXPECTED_COUNTS)
        for tid in UNEVALUATED_TRAPS:  # D-044 (6): not_testable until WP-12-19
            self.assertEqual(verdicts[tid]["result"], "not_testable")
            self.assertIn("no expectation logic", verdicts[tid]["evidence"])
        for tid, expected in PROBE2_RESULTS.items():
            self.assertEqual(verdicts[tid]["result"], expected, f"{tid}: {verdicts[tid]['evidence']}")
        for tid, v in verdicts.items():
            self.assertTrue(v["evidence"].strip(), f"{tid} evidence empty")

    def test_js_matrix_reproduces_probe2_when_rendering_inert(self):
        data = build_data()
        verdicts = evaluate_matrix(TRAPS, "js", build_ctx("js", inert=True), data)
        self.assertEqual(count_verdicts(verdicts), PROBE2_EXPECTED_COUNTS)
        for tid in UNEVALUATED_TRAPS:  # D-044 (6): not_testable until WP-12-19
            self.assertEqual(verdicts[tid]["result"], "not_testable")
            self.assertIn("no expectation logic", verdicts[tid]["evidence"])
        for tid, expected in PROBE2_RESULTS.items():
            self.assertEqual(verdicts[tid]["result"], expected, f"{tid}: {verdicts[tid]['evidence']}")
        # js-capture traps are not_testable specifically because of DETECTED inertness
        self.assertIn("inert", verdicts["js-only-link"]["evidence"])
        self.assertIn("vacuous", verdicts["never-place-bet"]["evidence"])

    def test_js_trap_passes_when_rendering_works(self):
        data = build_data(
            extra_urls=[(40, "/pages/js-only-target.html", 200, "JS-only target", None)],
            extra_findings=[_f(200, "render.links-delta", 22, "rendered-only link", "notice", {})],
        )
        verdicts = evaluate_matrix(TRAPS, "js", build_ctx("js", inert=False), data)
        self.assertEqual(verdicts["js-only-link"]["result"], "pass")

    def test_js_only_link_not_testable_in_adaptive(self):
        # D-024 (S1): adaptive renders a sample per pattern group and switches
        # only on material change, so it cannot guarantee a rendered capture of
        # /pages/js-link.html. js-only-link is not_testable in adaptive even when
        # the target WAS discovered (the gate is mode-based, not evidence-based);
        # JS mode still proves JS-only-link discovery for criterion #50.
        data = build_data(
            extra_urls=[(40, "/pages/js-only-target.html", 200, "JS-only target", None)],
            extra_findings=[_f(200, "render.links-delta", 22, "rendered-only link", "notice", {})],
        )
        ctx = build_ctx("adaptive", inert=False)
        ctx.pop("wire_probe_evidence", None)  # real adaptive audit, not a legacy wire probe
        v = evaluate_matrix(TRAPS, "adaptive", ctx, data)
        self.assertEqual(v["js-only-link"]["result"], "not_testable")
        self.assertIn("D-024", v["js-only-link"]["evidence"])
        jsv = evaluate_matrix(TRAPS, "js", build_ctx("js", inert=False), data)
        self.assertEqual(jsv["js-only-link"]["result"], "pass")

    def test_orphan_flips_to_pass_when_discovered_and_reported(self):
        data = build_data(
            extra_urls=[(41, "/pages/orphan.html", 200, "Orphan page", None)],
            extra_findings=[_f(201, "linking.orphan", 41, "orphan page", "warning", {})],
        )
        verdicts = evaluate_matrix(TRAPS, "http", build_ctx("http"), data)
        self.assertEqual(verdicts["orphan"]["result"], "pass")

    def test_duplicate_titles_flips_to_pass_with_duplicate_title_finding(self):
        data = build_data(extra_findings=[_f(202, "content.duplicate-title", 10, "duplicate title", "warning", {})])
        verdicts = evaluate_matrix(TRAPS, "http", build_ctx("http"), data)
        self.assertEqual(verdicts["duplicate-titles"]["result"], "pass")

    def test_thin_page_flips_to_pass_with_thin_text_on_url(self):
        data = build_data(extra_findings=[_f(203, "content.thin-text", 9, "thin text", "notice", {"wordCount": 6})])
        verdicts = evaluate_matrix(TRAPS, "http", build_ctx("http"), data)
        self.assertEqual(verdicts["thin-page"]["result"], "pass")

    def test_robots_blocked_passes_with_block_reason(self):
        data = build_data()
        for u in data["urls"]:
            if u["canonicalUrl"] == BASE + "/private/blocked.html":
                u["blockReason"] = "robots.txt disallow"
        verdicts = evaluate_matrix(TRAPS, "http", build_ctx("http"), data)
        self.assertEqual(verdicts["robots-blocked"]["result"], "pass")

    def test_mixed_content_not_testable_without_tls(self):
        data = build_data()
        v = evaluate_matrix(TRAPS, "http", build_ctx("http", tls=False), data)
        self.assertEqual(v["mixed-content"]["result"], "not_testable")
        self.assertIn("requires_tls", v["mixed-content"]["evidence"])

    def test_dual_mode_all_not_testable(self):
        for mode in ("dual", "adaptive"):
            v = evaluate_matrix(TRAPS, mode, {"wire_probe_evidence": "no wire support"}, {})
            self.assertEqual(count_verdicts(v), {"pass": 0, "partial": 0, "fail": 0, "not_testable": len(TRAPS)})

    def test_late_meta_change_not_testable_in_http_js(self):
        data = build_data()
        for mode in ("http", "js"):
            v = evaluate_matrix(TRAPS, mode, build_ctx(mode, inert=(mode == "js")), data)
            self.assertEqual(v["late-meta-change"]["result"], "not_testable")

    def test_selection_subset(self):
        data = build_data()
        sel = ["noindex", "canonical-conflict", "soft-404-server", "missing-alt"]
        v = evaluate_matrix(TRAPS, "http", build_ctx("http"), data, sel)
        self.assertEqual(set(v.keys()), set(sel))
        self.assertEqual(count_verdicts(v), {"pass": 4, "partial": 0, "fail": 0, "not_testable": 0})

    def test_pooling_recovers_cross_run_evidence(self):
        # probe-2 convention: the js run truncated by the time cap lacks the
        # internal 404 row; pooling with the http run recovers it (partial).
        http_data = build_data()
        js_data = build_data()
        js_data["urls"] = [u for u in js_data["urls"] if u["canonicalUrl"] != BASE + "/pages/does-not-exist.html"]
        js_data["id"] = "901"
        js_only = evaluate_matrix(TRAPS, "js", build_ctx("js", inert=True), js_data)
        self.assertEqual(js_only["broken-links"]["result"], "fail")  # per-run reality stays visible
        pooled = merge_audit_data([http_data, js_data])
        pv = evaluate_matrix(TRAPS, "js", build_ctx("js", inert=True), pooled)
        self.assertEqual(pv["broken-links"]["result"], "partial")
        self.assertEqual(pooled["id"], "900+901")


# --- D-038 live-websocket verdict: real stored render evidence ----------------
# The criterion-#54 fixture page (fixture-site/pages.mjs:151-161) serves
# <div id="odds">Connecting...</div> and the inline script replaces it with the
# pushed frame text "Home <num> - <num> Away". The script SOURCE keeps the
# 'Home ' + e.data + ' Away' concatenation, so it can never satisfy the odds
# pattern — the assertions below are only satisfiable by real feed data.

LIVE_ODDS_SCRIPT = (
    "<script>var ws = new WebSocket('ws://127.0.0.1:47311/ws/odds');"
    "ws.onmessage = function(e){ document.getElementById('odds')"
    ".textContent = 'Home ' + e.data + ' Away'; };</script>")
LIVE_ODDS_DOM = (
    "<html><head><title>Live odds</title></head><body><h1>Live odds</h1>"
    "<div id=\"odds\">Home 2.34 - 1.87 Away</div><p>odds odds odds</p>" + LIVE_ODDS_SCRIPT + "</body></html>")
LIVE_ODDS_DOM_STALLED = (
    "<html><head><title>Live odds</title></head><body><h1>Live odds</h1>"
    "<div id=\"odds\">Connecting...</div><p>odds odds odds</p>" + LIVE_ODDS_SCRIPT + "</body></html>")

DOCUMENT_ENTRY = {"url": BASE + "/live/odds.html", "resourceType": "document", "method": "GET",
                  "statusCode": 200, "mimeType": "text/html", "transferredBytes": 1400,
                  "encodedDataLength": 1400,
                  "timingJson": json.dumps({"requestTime": 1234.5, "sendStart": 1234.6, "receiveHeadersEnd": 1235.1}),
                  "fromCache": False, "fromServiceWorker": False}
# The REAL Chrome shape: the websocket entry comes from the webSocket* event family,
# 101 after the handshake, and its timingJson is a ResourceTiming payload with NO
# wallTime member (wallTime lives on the CDP event envelope).
WEBSOCKET_ENTRY = {"url": "ws://127.0.0.1:47311/ws/odds", "resourceType": "websocket", "method": "GET",
                   "statusCode": 101, "mimeType": None, "transferredBytes": 33, "encodedDataLength": 0,
                   "timingJson": json.dumps({"requestTime": 1236.0, "sendStart": 1236.1, "receiveHeadersEnd": 1236.4}),
                   "fromCache": False, "fromServiceWorker": False}


def live_artifacts(dom=LIVE_ODDS_DOM, waterfall=(DOCUMENT_ENTRY, WEBSOCKET_ENTRY), capture_source="Rendered"):
    return {"renderedDom": dom, "screenshotBase64": None, "consoleMessages": [],
            "networkWaterfall": list(waterfall), "captureSource": capture_source,
            "renderBrowser": {"product": "Chrome", "version": "131.0.0.0", "kind": "chrome"}}


def with_capture_source(data, value):
    for u in data["urls"]:
        if u["canonicalUrl"] == BASE + "/live/odds.html":
            u["captureSource"] = value
    return data


class LiveWebsocketVerdictTests(unittest.TestCase):
    """D-038: t_live_websocket asserts rendered + feed established in the stored
    waterfall + the feed replaced the placeholder. The wallTime render-window leg is
    gone (Chrome's response.timing never carries wallTime); the settles-without-cap
    fact is proven by the real-wire C# session test, not by stored artifacts."""

    def _eval(self, tid, data):
        return evaluate_matrix(TRAPS, "js", build_ctx("js", inert=False), data)[tid]

    def test_passes_on_rendered_dom_and_websocket_entry(self):
        data = with_capture_source(build_data(artifacts={"/live/odds.html": live_artifacts()}), "Rendered")
        v = self._eval("live-websocket", data)
        self.assertEqual(v["result"], "pass", v["evidence"])
        self.assertIn("1 websocket/streaming waterfall entry", v["evidence"])
        self.assertIn("Home 2.34 - 1.87 Away", v["evidence"])
        # The cap leg is CITED, not fabricated from artifacts (D-038).
        self.assertIn("LiveOdds_StreamingOnlyActivity_SettlesWithoutCap", v["evidence"])

    def test_fails_when_the_page_was_not_rendered(self):
        # Gate-run-2 reality for a raw-only capture: no artifacts, captureSource raw.
        data = with_capture_source(build_data(), "Raw")
        v = self._eval("live-websocket", data)
        self.assertEqual(v["result"], "fail")
        self.assertIn("NOT rendered", v["evidence"])

    def test_fails_when_no_websocket_entry_in_the_stored_waterfall(self):
        # Exactly audit 53: the document is the only waterfall entry because the
        # recorder never consumed the webSocket* family (the D-038 product defect).
        arts = live_artifacts(dom=LIVE_ODDS_DOM, waterfall=(DOCUMENT_ENTRY,))
        data = with_capture_source(build_data(artifacts={"/live/odds.html": arts}), "Rendered")
        v = self._eval("live-websocket", data)
        self.assertEqual(v["result"], "fail")
        self.assertIn("feed never established", v["evidence"])
        self.assertIn("1 waterfall entries", v["evidence"])

    def test_fails_when_the_placeholder_is_still_present(self):
        arts = live_artifacts(dom=LIVE_ODDS_DOM_STALLED)
        data = with_capture_source(build_data(artifacts={"/live/odds.html": arts}), "Rendered")
        v = self._eval("live-websocket", data)
        self.assertEqual(v["result"], "fail")
        self.assertIn("'Connecting...' placeholder is still present", v["evidence"])

    def test_fails_when_no_live_odds_value_replaced_the_placeholder(self):
        # Placeholder gone but no odds frame ever rendered (e.g. the feed errored).
        stalled_other = LIVE_ODDS_DOM_STALLED.replace("Connecting...", "Awaiting market data")
        arts = live_artifacts(dom=stalled_other)
        data = with_capture_source(build_data(artifacts={"/live/odds.html": arts}), "Rendered")
        v = self._eval("live-websocket", data)
        self.assertEqual(v["result"], "fail")
        self.assertIn("no live-odds value", v["evidence"])

    def test_passes_via_text_delta_fallback_without_rendered_dom(self):
        # No renderedDom artifact (e.g. the payload was trimmed) but the dual comparer
        # recorded the rendered visible text: the fallback leg proves the feed drove it.
        arts = live_artifacts(dom=None, waterfall=(DOCUMENT_ENTRY, WEBSOCKET_ENTRY))
        delta = _f(210, "render.text-delta", 29,
                   "rendered visible text differs from the response", "notice",
                   {"field": "text", "responseValue": "words=134; Live odds Connecting... odds",
                    "renderedValue": "words=138; Live odds Home 2.34 - 1.87 Away odds"})
        data = with_capture_source(build_data(artifacts={"/live/odds.html": arts}, extra_findings=[delta]), "Rendered")
        v = self._eval("live-websocket", data)
        self.assertEqual(v["result"], "pass", v["evidence"])
        self.assertIn("render.text-delta evidence renderedValue", v["evidence"])

    def test_fails_when_no_rendered_dom_evidence_exists_at_all(self):
        arts = live_artifacts(dom=None, waterfall=(DOCUMENT_ENTRY, WEBSOCKET_ENTRY))
        data = with_capture_source(build_data(artifacts={"/live/odds.html": arts}), "Rendered")
        v = self._eval("live-websocket", data)
        self.assertEqual(v["result"], "fail")
        self.assertIn("no rendered DOM exists", v["evidence"])

    def test_eventsource_feed_also_counts_as_streaming(self):
        sse = dict(WEBSOCKET_ENTRY, url=BASE + "/api/odds-stream", resourceType="eventsource", statusCode=200)
        arts = live_artifacts(dom=LIVE_ODDS_DOM, waterfall=(DOCUMENT_ENTRY, sse))
        data = with_capture_source(build_data(artifacts={"/live/odds.html": arts}), "Rendered")
        self.assertEqual(self._eval("live-websocket", data)["result"], "pass")

    def test_url_matched_by_path_counts_as_streaming(self):
        # A feed entry whose resourceType label is missing is still caught by /ws/odds.
        unlabeled = dict(WEBSOCKET_ENTRY, resourceType="other")
        arts = live_artifacts(dom=LIVE_ODDS_DOM, waterfall=(DOCUMENT_ENTRY, unlabeled))
        data = with_capture_source(build_data(artifacts={"/live/odds.html": arts}), "Rendered")
        self.assertEqual(self._eval("live-websocket", data)["result"], "pass")

    def test_not_testable_when_rendering_is_inert(self):
        # The mode/inertness gates are unchanged by D-038: no false pass without rendering.
        data = with_capture_source(build_data(artifacts={"/live/odds.html": live_artifacts()}), "Rendered")
        v = evaluate_matrix(TRAPS, "js", build_ctx("js", inert=True), data)["live-websocket"]
        self.assertEqual(v["result"], "not_testable")
        self.assertIn("inert", v["evidence"])
        h = evaluate_matrix(TRAPS, "http", build_ctx("http"), data)["live-websocket"]
        self.assertEqual(h["result"], "not_testable")


if __name__ == "__main__":
    unittest.main()