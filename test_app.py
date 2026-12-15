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


if __name__ == "__main__":
    unittest.main()
