"""Regenerate tests/ranking_cases.json from the Python ranking (app.search).

The file is the reference both implementations are tested against: the Python service
(test_app.py) and the Command Palette extension's C# port (extensions/cmdpal). Regenerate it only
when the ranking changes on purpose, review the diff, then port the change to C#.
Run from the repository root: python tests/make_ranking_cases.py
"""

import json
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(__file__), ".."))
import app  # noqa: E402

PROJECTS = [
    ("Payment_Gateway_Service_Infrastructure/Payment_Gateway_Service_Infrastructure",
     "Payment_Gateway_Service_Infrastructure", "2026-12-14T00:00:00Z"),
    ("payments/pgs-api", "pgs-api", "2026-12-10T00:00:00Z"),
    ("payments/pgs-dashboard", "PGS Dashboard", "2026-11-02T00:00:00Z"),
    ("payments/PricingGridService", "PricingGridService", "2026-10-20T00:00:00Z"),
    ("platform/gitlab-ci-templates", "gitlab-ci-templates", "2026-12-12T00:00:00Z"),
    ("platform/terraform-modules", "terraform-modules", "2026-12-01T00:00:00Z"),
    ("platform/observability/grafana-dashboards", "Grafana Dashboards", "2026-11-28T00:00:00Z"),
    ("platform/k8s-cluster-config", "k8s-cluster-config", "2026-11-15T00:00:00Z"),
    ("web/customer-portal", "Customer Portal", "2026-12-13T00:00:00Z"),
    ("web/design-system", "design-system", "2026-12-05T00:00:00Z"),
    ("web/marketing-site", "marketing-site", "2026-09-30T00:00:00Z"),
    ("imaging/graphics-management", "Graphics Management", "2026-12-08T00:00:00Z"),
    ("tools/HTTPServerUtils", "HTTPServerUtils", "2026-07-01T00:00:00Z"),
    ("tools/release-bot", "release-bot", ""),
    ("data/etl.pipelines_v2", "etl.pipelines_v2", "2026-11-21T00:00:00Z"),
]

CASES = [
    ("pgs", {}), ("PGS", {}), ("pgsi", {}), ("paygatser", {}), ("graph man", {}), ("tfmod", {}),
    ("web", {}), ("gitlab", {}), ("dash", {}), ("http serv", {}), ("hsu", {}), ("etl v2", {}),
    ("k8s", {}), ("platform/terraform-modules", {}), ("zzz", {}),
    ("pgs", {"payments/pricinggridservice": 3}),
    ("dash", {"platform/observability/grafana-dashboards": 1000000}),
    ("release", {}), ("   ", {}),
]


def main():
    projects = [app.Project(p, n, "https://gitlab.example/" + p, a) for p, n, a in PROJECTS]
    out = {
        "_comment": "Shared ranking test cases: test_app.py (Python) and the C# tests must both return "
                    "exactly these results. Regenerate only on purpose: python tests/make_ranking_cases.py",
        "limit": 10,
        "projects": [{"path": p, "name": n, "last_activity_at": a} for p, n, a in PROJECTS],
        "cases": [{"query": q, "usage": u,
                   "expected": [[p.path, s] for s, p in app.search(projects, q, limit=10, usage=u)]}
                  for q, u in CASES],
    }
    path = os.path.join(os.path.dirname(__file__), "ranking_cases.json")
    with open(path, "w", encoding="utf-8", newline="\n") as f:
        json.dump(out, f, indent=1)
        f.write("\n")
    print(f"{path}: {len(out['cases'])} cases")


if __name__ == "__main__":
    main()
