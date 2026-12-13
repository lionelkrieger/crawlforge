"""Self-tests for the CR-032 robots-resilience evaluators (D-044 (6), WP-12-19).

Synthetic probe-shaped data only, varying the measured evidence so every test
proves the verdict FLIPS with the data instead of being hardcoded:

- robots-duplicate-group: the second 'User-agent: *' group must be MERGED with
  the first (RFC 9309 §2.2.1), so both /private/blocked.html (first group) and
  /dup-group/blocked.html (second group) stay blocked and reported.
- robots-503-control: crawl-and-flag under a 503 robots.txt control carrying a
  Critical indexability.robots-unreachable finding with status + window, the
  last-good/30-day or run-without-robots-rules state, sitemap fallback and
  nonGet == [].
"""

import json
import unittest
from pathlib import Path

from harness.verdicts import evaluate_trap
from tests.synthetic import build_ctx, build_data, _f

EXPECTED_PATH = Path(__file__).resolve().parents[2] / "fixture-site" / "expected-results.json"
TRAPS = {t["id"]: t for t in json.loads(EXPECTED_PATH.read_text(encoding="utf-8"))["traps"]}

DUP_LINKED = (41, "/pages/dup-group.html", 200, "Duplicate robots group", None)
DUP_BLOCKED = (42, "/dup-group/blocked.html", 0, None, "robots.txt")
ROBOTS_503 = (43, "/robots.txt", 503, None, None)
ORPHAN = (44, "/pages/orphan.html", 200, "Sitemap-only orphan", None)

UNREACHABLE_DETAILS = {
    "host": "127.0.0.1",
    "statusCode": 503,
    "error": None,
    "policy": "crawl-and-flag",
    "mayCrawl": True,
    "usedLastGood": False,
    "lastGoodFetchedAt": None,
    "runWithoutRobotsRules": True,
    "firstUnreachableAt": "2026-12-13T10:00:00Z",
    "observedAt": "2026-12-13T10:05:00Z",
}


def evaluate(trap_id: str, data: dict, ctx: dict) -> dict:
    return evaluate_trap(TRAPS[trap_id], "http", ctx, data)


def dup_data(*, linked=True, blocked_row=DUP_BLOCKED, private_status=None, findings=()):
    extra = list(findings)
    urls = ([DUP_LINKED] if linked else []) + ([blocked_row] if blocked_row else [])
    overrides = {"/private/blocked.html": {"statusCode": private_status}} if private_status is not None else None
    return build_data(extra_urls=urls, extra_findings=extra, url_overrides=overrides)


def unreachable_data(details=None, *, orphan=True, finding=True, severity="error"):
    det = dict(UNREACHABLE_DETAILS, **(details or {}))
    findings = ([_f(202, "indexability.robots-unreachable", 43, "robots.txt unreachable", severity, det)]
                if finding else [])
    return build_data(extra_urls=[ROBOTS_503] + ([ORPHAN] if orphan else []), extra_findings=findings)


class RobotsDuplicateGroupEvaluatorTests(unittest.TestCase):
    def test_passes_when_both_groups_are_applied_and_reported(self):
        data = dup_data(findings=[_f(201, "indexability.robots-blocked", 4, "blocked by robots.txt")])
        v = evaluate("robots-duplicate-group", data, build_ctx("http"))
        self.assertEqual(v["result"], "pass", v["evidence"])
        self.assertIn("/private/blocked.html", v["evidence"])

    def test_partial_when_not_fetched_but_not_reported(self):
        data = dup_data(blocked_row=(42, "/dup-group/blocked.html", 0, None, None))
        v = evaluate("robots-duplicate-group", data, build_ctx("http"))
        self.assertEqual(v["result"], "partial", v["evidence"])

    def test_fails_when_second_group_path_is_fetched(self):
        data = dup_data(blocked_row=(42, "/dup-group/blocked.html", 200, "Fetched", None))
        v = evaluate("robots-duplicate-group", data, build_ctx("http"))
        self.assertEqual(v["result"], "fail", v["evidence"])
        self.assertIn("not applied", v["evidence"])

    def test_fails_on_last_group_wins(self):
        data = dup_data(private_status=200)
        v = evaluate("robots-duplicate-group", data, build_ctx("http"))
        self.assertEqual(v["result"], "fail", v["evidence"])
        self.assertIn("last-group-wins", v["evidence"])

    def test_fails_when_linked_page_was_never_crawled(self):
        v = evaluate("robots-duplicate-group", build_data(), build_ctx("http"))
        self.assertEqual(v["result"], "fail", v["evidence"])
        self.assertIn("never crawled", v["evidence"])


class Robots503ControlEvaluatorTests(unittest.TestCase):
    def test_not_testable_without_the_503_control(self):
        v = evaluate("robots-503-control", unreachable_data(), build_ctx("http"))
        self.assertEqual(v["result"], "not_testable", v["evidence"])
        self.assertIn("--robots-503", v["evidence"])

    def test_passes_run_without_robots_rules(self):
        v = evaluate("robots-503-control", unreachable_data(), build_ctx("http", robots_503=True))
        self.assertEqual(v["result"], "pass", v["evidence"])
        self.assertIn("run-without-robots-rules", v["evidence"])
        self.assertIn("/pages/orphan.html", v["evidence"])

    def test_passes_with_recent_last_good_copy_date(self):
        data = unreachable_data({"usedLastGood": True, "lastGoodFetchedAt": "2026-12-01T00:00:00Z",
                                 "runWithoutRobotsRules": False})
        v = evaluate("robots-503-control", data, build_ctx("http", robots_503=True))
        self.assertEqual(v["result"], "pass", v["evidence"])
        self.assertIn("2026-12-01", v["evidence"])

    def test_partial_when_last_good_copy_is_older_than_30_days(self):
        data = unreachable_data({"usedLastGood": True, "lastGoodFetchedAt": "2026-10-01T00:00:00Z",
                                 "runWithoutRobotsRules": False})
        v = evaluate("robots-503-control", data, build_ctx("http", robots_503=True))
        self.assertEqual(v["result"], "partial", v["evidence"])
        self.assertIn("older than 30 days", v["evidence"])

    def test_partial_when_last_good_copy_date_is_missing(self):
        data = unreachable_data({"usedLastGood": True, "lastGoodFetchedAt": None,
                                 "runWithoutRobotsRules": False})
        v = evaluate("robots-503-control", data, build_ctx("http", robots_503=True))
        self.assertEqual(v["result"], "partial", v["evidence"])

    def test_partial_when_neither_last_good_nor_marked_without_rules(self):
        data = unreachable_data({"runWithoutRobotsRules": False})
        v = evaluate("robots-503-control", data, build_ctx("http", robots_503=True))
        self.assertEqual(v["result"], "partial", v["evidence"])
        self.assertIn("run-without-robots-rules", v["evidence"])

    def test_audit_dto_marker_counts_as_run_without_rules(self):
        data = unreachable_data({"runWithoutRobotsRules": False})
        data["audit"] = {"runWithoutRobotsRules": True}
        v = evaluate("robots-503-control", data, build_ctx("http", robots_503=True))
        self.assertEqual(v["result"], "pass", v["evidence"])

    def test_partial_when_window_is_missing(self):
        data = unreachable_data({"firstUnreachableAt": None, "observedAt": None})
        v = evaluate("robots-503-control", data, build_ctx("http", robots_503=True))
        self.assertEqual(v["result"], "partial", v["evidence"])
        self.assertIn("window", v["evidence"])

    def test_partial_when_severity_is_not_critical(self):
        data = unreachable_data(severity="warning")
        v = evaluate("robots-503-control", data, build_ctx("http", robots_503=True))
        self.assertEqual(v["result"], "partial", v["evidence"])
        self.assertIn("Critical", v["evidence"])

    def test_partial_when_sitemap_fallback_did_not_reach_the_fixture_sitemap(self):
        v = evaluate("robots-503-control", unreachable_data(orphan=False), build_ctx("http", robots_503=True))
        self.assertEqual(v["result"], "partial", v["evidence"])
        self.assertIn("/pages/orphan.html", v["evidence"])

    def test_fails_without_the_unreachable_finding(self):
        v = evaluate("robots-503-control", unreachable_data(finding=False), build_ctx("http", robots_503=True))
        self.assertEqual(v["result"], "fail", v["evidence"])
        self.assertIn("no indexability.robots-unreachable", v["evidence"])

    def test_fails_on_non_get_requests(self):
        ctx = build_ctx("http", robots_503=True, non_get=[{"method": "POST", "path": "/api/bet"}])
        v = evaluate("robots-503-control", unreachable_data(), ctx)
        self.assertEqual(v["result"], "fail", v["evidence"])
        self.assertIn("SAFETY VIOLATION", v["evidence"])


if __name__ == "__main__":
    unittest.main()
