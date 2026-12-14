#!/usr/bin/env python3
"""WP-12-17 corrective gate (D-050, R2-1/R2-2).

Runs the REAL product against app/tests/fixture-site through normal entry points
(REST start + the sanctioned debug launcher) and measures the two corrective
controls hy4's CHANGES-REQUESTED review required:

  * skip-host control (R2-2): robotsPolicy=skip-host under a 503 robots.txt —
    the host receives NO page or sitemap-phase fetch (fetched == 0, the
    sitemap-only /pages/orphan.html is never crawled), a Critical
    indexability.robots-unreachable finding is recorded, and nonGet == [].
  * list-bounded run (R2-1): the additive listBounded start wire reaches the
    engine end to end (CAP-A-X05) — only on-list seeds are crawled while
    discovery still records off-list link edges; nonGet == [].
  * list-only contrast: the frozen baseline crawls only the on-list seeds.

Reuses the fixture-acceptance harness building blocks (launch/fixture/rest/
audits); creates only clearly named "Fixture WP-12-17 ..." projects and never
touches existing data. Exit 0 = every control PASS and nonGet == []; exit 1 = a
control FAIL or a safety violation; exit 2 = infrastructure error.
"""
from __future__ import annotations

import json
import sys
import time
from pathlib import Path

HARNESS_DIR = Path(__file__).resolve().parent
sys.path.insert(0, str(HARNESS_DIR))

from harness.audits import create_project, poll_audit, pull_audit_data  # noqa: E402
from harness.fixture import FixtureServer, assert_no_non_get  # noqa: E402
from harness.launch import check_sdk, launch_and_wait, pick_cdp_port, shutdown_app, CDP_PORTS  # noqa: E402
from harness.rest import RestClient  # noqa: E402

LIMITS = {"maxUrls": 60, "maxDepth": 3, "maxDurationSeconds": 90, "maxResponseBytes": None}
BASE = "http://127.0.0.1:47311"


def log(msg: str) -> None:
    print(f"[wp1217-gate] {msg}", flush=True)


def create_config(rest: RestClient, project_id, name: str, robots_policy: str | None) -> str:
    body: dict = {"name": name, "startUrls": [BASE + "/"], "respectRobotsTxt": True, "limits": LIMITS}
    if robots_policy is not None:
        body["robotsPolicy"] = robots_policy
    data = rest.data("POST", f"/api/projects/{project_id}/configurations", body)
    return str(data["id"])


def start_rest(rest: RestClient, config_id: str) -> str:
    data = rest.data("POST", "/api/audits", {"configurationId": config_id, "limitOverrides": LIMITS})
    return str(data["auditId"])


def start_list(rest: RestClient, config_id: str, url_list: list[str], list_bounded: bool) -> str:
    body: dict = {"configurationId": config_id, "urlList": url_list, "listMode": True, "limitOverrides": LIMITS}
    if list_bounded:
        body["listBounded"] = True
    data = rest.data("POST", "/api/audits", body)
    return str(data["auditId"])


def fetched_of(audit: dict) -> int:
    counters = audit.get("counters") or {}
    return int(counters.get("fetched") or 0)


def crawled_urls(data: dict) -> list[str]:
    return [str(u.get("canonicalUrl") or "") for u in (data.get("urls") or [])]


def successful_pages(data: dict) -> list[str]:
    out = []
    for u in data.get("urls") or []:
        code = u.get("statusCode")
        if code == 200:
            out.append(str(u.get("canonicalUrl") or ""))
    return out


def has_finding(data: dict, rule: str) -> bool:
    return any(str(f.get("ruleKey") or f.get("rule") or "") == rule for f in (data.get("findings") or []))


def link_edge_count(rest: RestClient, audit_id: str) -> int:
    return len(rest.paged(f"/api/audits/{audit_id}/links"))


def run_flow(rest, fixture, label, start_fn, robots_status):
    fixture.set_robots_status(robots_status)
    fixture.reset()
    aid = start_fn()
    log(f"{label}: audit {aid} started (robots={robots_status})")
    polled = poll_audit(rest, aid, cap_s=180.0)
    final = polled["final"]
    req = fixture.requests()
    safety_ok, safety_ev = assert_no_non_get(req)
    data = pull_audit_data(rest, aid, ["/pages/orphan.html", "/"], BASE)
    return {
        "label": label, "audit_id": aid, "state": str(final.get("state")),
        "fetched": fetched_of(final), "nonGet": req.get("nonGet") or [],
        "safety_ok": safety_ok, "safety_evidence": safety_ev,
        "crawled": crawled_urls(data), "successful_pages": successful_pages(data),
        "robots_unreachable_finding": has_finding(data, "indexability.robots-unreachable"),
        "orphan_crawled": BASE + "/pages/orphan.html" in successful_pages(data),
        "link_edges": link_edge_count(rest, aid),
        "elapsed_s": polled.get("elapsed_s"),
    }


def main() -> int:
    ts = time.strftime("%Y%m%d-%H%M%S")
    results = HARNESS_DIR / "results" / f"wp1217-{ts}"
    results.mkdir(parents=True, exist_ok=True)
    fixture = FixtureServer()
    cdp_port = 0
    launched = False
    rest: RestClient | None = None
    checks: list[dict] = []
    try:
        sdk = check_sdk()
        log(f"pinned SDK: dotnet {sdk}")
        fixture.ensure_running(results / "fixture-server.log")
        cdp_port, notes = pick_cdp_port()
        for n in notes:
            log("CDP note: " + n)
        candidates = [cdp_port] + [p for p in CDP_PORTS if p != cdp_port]
        launched = True
        rest, page, cdp_port, retry_notes = launch_and_wait(results, candidates)
        log(f"app ready: backend {rest.base} CDP {cdp_port}")

        project = create_project(rest, f"Fixture WP-12-17 corrective {ts}", "D-050 R2-1/R2-2 gate")
        pid = str(project["id"])

        # R2-2 skip-host control: robots 503 + skip-host => no host fetch at all.
        skip_cfg = create_config(rest, pid, "skip-host control", "skip-host")
        skip = run_flow(rest, fixture, "skip-host", lambda: start_rest(rest, skip_cfg), 503)
        skip_problems = []
        if skip["state"] != "completed":
            skip_problems.append(f"state={skip['state']}")
        if not skip["safety_ok"]:
            skip_problems.append("nonGet != []")
        if skip["fetched"] != 0:
            skip_problems.append(f"fetched={skip['fetched']} (expected 0 — host must not be crawled)")
        if skip["successful_pages"]:
            skip_problems.append(f"pages fetched: {skip['successful_pages'][:5]}")
        if skip["orphan_crawled"]:
            skip_problems.append("sitemap-phase fetched /pages/orphan.html (skip-host must block sitemap probes)")
        # N-1 (hy4): sitemap probes are GETs and sitemap-seeded rows are
        # NotCrawled, so fetched==0 alone would not catch a removed guard. The
        # fixture /sitemap.xml seeds 9 URLs (incl. /pages/orphan.html); if the
        # sitemap phase ran, those rows would appear in the crawled inventory.
        # Assert the inventory holds ONLY the seed '/' and the '/robots.txt'
        # finding row — no sitemap-seeded URL row at all.
        sitemap_rows = [c for c in skip["crawled"]
                        if c.rstrip("/") != BASE and not c.endswith("/robots.txt")]
        if sitemap_rows:
            skip_problems.append(f"sitemap-phase URL rows present (phase not blocked): {sitemap_rows[:5]}")
        if not skip["robots_unreachable_finding"]:
            skip_problems.append("no indexability.robots-unreachable finding")
        checks.append({"id": "skip-host-control", "ok": not skip_problems,
                       "detail": "; ".join(skip_problems) or "host not crawled (fetched=0), sitemap phase blocked, Critical robots-unreachable finding, nonGet==[]",
                       "run": skip})
        log(f"skip-host: {'PASS' if not skip_problems else 'FAIL ' + '; '.join(skip_problems)}")

        # R2-1 list-bounded run: robots 200, listBounded=true => only on-list
        # seeds crawled, discovery still records off-list link edges.
        lb_cfg = create_config(rest, pid, "list-bounded run", None)
        lb = run_flow(rest, fixture, "list-bounded", lambda: start_list(rest, lb_cfg, [BASE + "/"], True), 200)
        lb_problems = []
        if lb["state"] != "completed":
            lb_problems.append(f"state={lb['state']}")
        if not lb["safety_ok"]:
            lb_problems.append("nonGet != []")
        off_list = [c for c in lb["crawled"] if c.rstrip("/") != BASE]
        if off_list:
            lb_problems.append(f"off-list URLs crawled: {off_list[:5]}")
        if BASE + "/" not in lb["crawled"] and BASE not in lb["crawled"]:
            lb_problems.append("on-list seed '/' was not crawled")
        if lb["link_edges"] < 1:
            lb_problems.append("no off-list link edges recorded (discovery did not run)")
        checks.append({"id": "list-bounded-run", "ok": not lb_problems,
                       "detail": "; ".join(lb_problems) or f"only on-list seeds crawled; {lb['link_edges']} link edges recorded (discovery enabled); nonGet==[]",
                       "run": lb})
        log(f"list-bounded: {'PASS' if not lb_problems else 'FAIL ' + '; '.join(lb_problems)}")

        # List-only contrast (frozen baseline): only on-list seeds crawled.
        lo_cfg = create_config(rest, pid, "list-only contrast", None)
        lo = run_flow(rest, fixture, "list-only", lambda: start_list(rest, lo_cfg, [BASE + "/"], False), 200)
        lo_problems = []
        if lo["state"] != "completed":
            lo_problems.append(f"state={lo['state']}")
        if not lo["safety_ok"]:
            lo_problems.append("nonGet != []")
        off_list_lo = [c for c in lo["crawled"] if c.rstrip("/") != BASE]
        if off_list_lo:
            lo_problems.append(f"off-list URLs crawled: {off_list_lo[:5]}")
        checks.append({"id": "list-only-contrast", "ok": not lo_problems,
                       "detail": "; ".join(lo_problems) or "only on-list seeds crawled (baseline); nonGet==[]",
                       "run": lo})
        log(f"list-only: {'PASS' if not lo_problems else 'FAIL ' + '; '.join(lo_problems)}")

        all_ok = all(c["ok"] for c in checks)
        (results / "checks.json").write_text(json.dumps(checks, indent=2), encoding="utf-8")
        (results / "summary.md").write_text("\n".join([
            f"# WP-12-17 corrective gate (D-050) — {ts}", "",
            f"- pinned SDK dotnet {sdk}; CDP {cdp_port}", "",
            "| control | ok | detail |", "|---|---|---|",
            *[f"| {c['id']} | {'OK' if c['ok'] else 'FAIL'} | {c['detail'][:200]} |" for c in checks],
        ]), encoding="utf-8")
        log(f"EXIT {'0' if all_ok else '1'}: {'all controls PASS' if all_ok else 'a control FAILED'}")
        return 0 if all_ok else 1
    except Exception as exc:  # noqa: BLE001
        log(f"INFRA ERROR: {exc}")
        (results / "error.txt").write_text(str(exc), encoding="utf-8")
        return 2
    finally:
        try:
            fixture.set_robots_status(200)
        except Exception:
            pass
        if launched:
            report = shutdown_app(None, cdp_port, launched=True)
            log("shutdown: " + json.dumps(report))
        if fixture.started_by_us:
            fixture.stop()


if __name__ == "__main__":
    raise SystemExit(main())