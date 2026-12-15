import http.client
import json
import os
import tempfile
import threading
import unittest
from http.server import ThreadingHTTPServer

import app
from app import Project, search, words_of


def P(path, activity="2026-01-01T00:00:00Z"):
    return Project(path, path.rsplit("/", 1)[-1], "https://gitlab.example/" + path, activity)


PROJECTS = [
    P("Payment_Gateway_Service_Infrastructure/Payment_Gateway_Service_Infrastructure"),
    P("acme/imaging/graphics-management"),
    P("acme/gitlab-templates"),
    P("acme/pgs-tools"),
    P("acme/PricingGridService"),
    P("acme/order-tracker-manager", "2026-12-01T00:00:00Z"),
    P("acme/order-tracker-setup", "2026-06-01T00:00:00Z"),
]


def paths(query, usage=None):
    return [p.path for _, p in search(PROJECTS, query, usage=usage or {})]


class Matching(unittest.TestCase):
    def test_words(self):
        self.assertEqual(words_of("PricingGridService"), ["pricing", "grid", "service"])
        self.assertEqual(words_of("a/b-c_d.e f"), ["a", "b", "c", "d", "e", "f"])
        self.assertEqual(words_of("HTTPServer"), ["http", "server"])

    def test_acronym(self):
        r = paths("PGS")
        self.assertIn("Payment_Gateway_Service_Infrastructure/Payment_Gateway_Service_Infrastructure", r)
        self.assertIn("acme/PricingGridService", r)
        # name prefix and acronym prefix share a tier
        scores = {p.path: s for s, p in search(PROJECTS, "pgs", usage={})}
        self.assertEqual(scores["acme/pgs-tools"], scores["acme/PricingGridService"])
        self.assertEqual(scores["acme/pgs-tools"], scores[
            "Payment_Gateway_Service_Infrastructure/Payment_Gateway_Service_Infrastructure"])

    def test_acronym_full(self):
        self.assertEqual(paths("pgsi")[0],
                         "Payment_Gateway_Service_Infrastructure/Payment_Gateway_Service_Infrastructure")

    def test_prefix_beats_substring(self):
        self.assertEqual(paths("templ"), ["acme/gitlab-templates"])
        self.assertEqual(paths("gitlab")[0], "acme/gitlab-templates")

    def test_word_prefixes(self):
        self.assertEqual(paths("paygatser")[0],
                         "Payment_Gateway_Service_Infrastructure/Payment_Gateway_Service_Infrastructure")
        self.assertEqual(paths("graph man"), ["acme/imaging/graphics-management"])

    def test_multiword_needs_all(self):
        self.assertEqual(paths("acme templates"), ["acme/gitlab-templates"])
        self.assertEqual(paths("acme nothingmatches"), [])

    def test_recent_activity_breaks_ties(self):
        self.assertEqual(paths("order track")[:2],
                         ["acme/order-tracker-manager", "acme/order-tracker-setup"])

    def test_subsequence(self):
        self.assertEqual(paths("gtmpl"), ["acme/gitlab-templates"])

    def test_usage_reorders_within_tier(self):
        pgsi = "Payment_Gateway_Service_Infrastructure/Payment_Gateway_Service_Infrastructure"
        self.assertNotEqual(paths("pgs")[0], pgsi)
        self.assertEqual(paths("pgs", usage={pgsi.lower(): 1})[0], pgsi)

    def test_usage_never_crosses_tiers(self):
        # many opens of a subsequence match do not beat a substring match
        self.assertEqual(app.usage_bonus(10**6), 49)
        heavy = {"acme/imaging/graphics-management": 10**6}
        self.assertEqual(paths("gitlab", usage=heavy)[0], "acme/gitlab-templates")

    def test_empty(self):
        self.assertEqual(paths("   "), [])


class Go(unittest.TestCase):
    def setUp(self):
        app.INDEX.set(PROJECTS, "now")
        self.tmp = tempfile.TemporaryDirectory()
        app.USAGE_PATH = os.path.join(self.tmp.name, "usage.json")
        app.USAGE.counts = {}

    def tearDown(self):
        self.tmp.cleanup()

    def test_go_records_usage_then_pgs_opens_it(self):
        pgsi = "Payment_Gateway_Service_Infrastructure/Payment_Gateway_Service_Infrastructure"
        self.assertIn("/search?search=", app.go_target("pgs"))  # ambiguous at first
        app.go_target(pgsi)  # chosen from the suggestions
        self.assertEqual(app.go_target("pgs"), "https://gitlab.example/" + pgsi)
        app.USAGE.counts = {}
        app.USAGE.load()
        self.assertEqual(app.USAGE.counts[pgsi.lower()], 2)

    def test_exact_path(self):
        self.assertEqual(app.go_target("acme/gitlab-templates"),
                         "https://gitlab.example/acme/gitlab-templates")

    def test_single_best(self):
        self.assertEqual(app.go_target("pgsi"),
                         "https://gitlab.example/Payment_Gateway_Service_Infrastructure/"
                         "Payment_Gateway_Service_Infrastructure")

    def test_ambiguous_goes_to_search(self):
        self.assertTrue(app.go_target("acme").startswith(app.GITLAB_URL + "/search?search="))


class Http(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        app.INDEX.set(PROJECTS, "now")
        cls.server = ThreadingHTTPServer(("127.0.0.1", 0), app.Handler)
        cls.port = cls.server.server_address[1]
        threading.Thread(target=cls.server.serve_forever, daemon=True).start()

    @classmethod
    def tearDownClass(cls):
        cls.server.shutdown()

    def get(self, path, host=None):
        c = http.client.HTTPConnection("127.0.0.1", self.port, timeout=5)
        c.request("GET", path, headers={"Host": host or f"127.0.0.1:{self.port}"})
        r = c.getresponse()
        return r.status, r.getheader("Content-Type"), r.read().decode()

    def test_suggest(self):
        status, ctype, body = self.get("/suggest?q=pgsi")
        self.assertEqual(status, 200)
        self.assertTrue(ctype.startswith("application/json"))
        q, items = json.loads(body)
        self.assertEqual(q, "pgsi")
        self.assertEqual(items[0], "Payment_Gateway_Service_Infrastructure/Payment_Gateway_Service_Infrastructure")

    def test_projects_endpoint(self):
        status, ctype, body = self.get("/projects?q=pgsi")
        self.assertEqual(status, 200)
        d = json.loads(body)
        self.assertEqual(d["query"], "pgsi")
        self.assertIsNone(d["warning"])
        self.assertEqual(d["projects"][0], {
            "path": "Payment_Gateway_Service_Infrastructure/Payment_Gateway_Service_Infrastructure",
            "name": "Payment_Gateway_Service_Infrastructure",
            "web_url": "https://gitlab.example/Payment_Gateway_Service_Infrastructure/"
                       "Payment_Gateway_Service_Infrastructure"})

    def test_opensearch_description(self):
        status, ctype, body = self.get("/opensearch.xml", host=f"localhost:{self.port}")
        self.assertEqual(status, 200)
        self.assertIn(f'template="http://localhost:{self.port}/suggest?q={{searchTerms}}"', body)
        self.assertIn("application/x-suggestions+json", body)

    def test_home_links_opensearch(self):
        self.assertIn('rel="search"', self.get("/")[2])

    def test_foreign_host_refused(self):
        # DNS rebinding: a hostile domain pointed at 127.0.0.1 must not read the list
        self.assertEqual(self.get("/suggest?q=pgs", host="evil.example")[0], 403)
        self.assertEqual(self.get("/suggest?q=pgs", host="evil.example:8765")[0], 403)

    def test_host_forms(self):
        for h in ("127.0.0.1", "127.0.0.1:8765", "localhost:1", "[::1]:8765", "LOCALHOST"):
            self.assertTrue(app.host_allowed(h), h)
        for h in ("", None, "127.0.0.1.evil.example", "[::2]:80"):
            self.assertFalse(app.host_allowed(h), h)


class SharedRankingCases(unittest.TestCase):
    """tests/ranking_cases.json: the same file the C# port of the ranking is tested against."""

    def test_cases(self):
        path = os.path.join(os.path.dirname(os.path.abspath(__file__)), "tests", "ranking_cases.json")
        with open(path, encoding="utf-8") as f:
            data = json.load(f)
        projects = [Project(p["path"], p["name"], "", p["last_activity_at"]) for p in data["projects"]]
        for case in data["cases"]:
            with self.subTest(query=case["query"], usage=case["usage"]):
                got = [[p.path, s] for s, p in search(projects, case["query"], limit=data["limit"],
                                                          usage=case["usage"])]
                self.assertEqual(got, case["expected"])


KEY = "k" * 20 + "_-AbC0123456789xyz"


class Remote(Http):
    """Same server, with an access key: what a VPS or Render deployment runs."""

    def setUp(self):
        self.saved = app.ACCESS_KEY, app.HOST_CHECK
        app.ACCESS_KEY, app.HOST_CHECK = KEY, False

    def tearDown(self):
        app.ACCESS_KEY, app.HOST_CHECK = self.saved

    # the local-mode tests of Http do not apply here
    test_suggest = test_opensearch_description = test_home_links_opensearch = test_projects_endpoint = None
    test_foreign_host_refused = None

    def test_keyed_suggest(self):
        status, _, body = self.get(f"/k/{KEY}/suggest?q=pgsi", host="quickopen.example.com")
        self.assertEqual(status, 200)
        self.assertEqual(json.loads(body)[1][0],
                         "Payment_Gateway_Service_Infrastructure/Payment_Gateway_Service_Infrastructure")

    def test_without_or_wrong_key_is_404(self):
        for path in ("/suggest?q=pgs", "/go?q=pgs", "/", "/opensearch.xml", f"/k/{KEY[:-1]}/suggest?q=a",
                     f"/k/{KEY}x/suggest?q=a", "/k//suggest?q=a", f"/K/{KEY}/suggest?q=a"):
            self.assertEqual(self.get(path, host="quickopen.example.com")[0], 404, path)

    def test_bare_health_reveals_nothing(self):
        status, _, body = self.get("/health", host="quickopen.example.com")
        self.assertEqual((status, json.loads(body)), (200, {"status": "ok"}))
        status, _, body = self.get(f"/k/{KEY}/health", host="quickopen.example.com")
        self.assertIn("projects", json.loads(body))

    def test_urls_use_forwarded_https_and_key(self):
        c = http.client.HTTPConnection("127.0.0.1", self.port, timeout=5)
        c.request("GET", f"/k/{KEY}/opensearch.xml",
                  headers={"Host": "quickopen.example.com", "X-Forwarded-Proto": "https"})
        body = c.getresponse().read().decode()
        self.assertIn(f'template="https://quickopen.example.com/k/{KEY}/suggest?q={{searchTerms}}"', body)

    def test_home_redirects_to_slash_and_shows_urls(self):
        c = http.client.HTTPConnection("127.0.0.1", self.port, timeout=5)
        c.request("GET", f"/k/{KEY}", headers={"Host": "q.example"})
        r = c.getresponse()
        self.assertEqual((r.status, r.getheader("Location")), (302, f"/k/{KEY}/"))
        body = self.get(f"/k/{KEY}/", host="q.example")[2]
        self.assertIn(f"http://q.example/k/{KEY}/suggest?q={{query}}", body)
        self.assertIn("treat them like a password", body)

    def test_key_format(self):
        self.assertTrue(app.KEY_PATTERN.fullmatch(KEY))
        for bad in ("short", "x" * 31, "a" * 31 + "/", "a" * 40 + "+"):
            self.assertFalse(app.KEY_PATTERN.fullmatch(bad), bad)


if __name__ == "__main__":
    unittest.main()
