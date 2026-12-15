"""quickopen-for-gitlab: fuzzy search suggestions for your GitLab projects, for Listary, browsers
and any other OpenSearch client.

Endpoints (under /k/<ACCESS_KEY> when an access key is set, for hosting on a server):
  /suggest?q=...    OpenSearch suggestions: ["q", ["group/project", ...]]
  /projects?q=...   the same matches with name and web URL, plus the warning (Command Palette extension)
  /go?q=...         redirect to the project (exact path or single best match), else GitLab search
  /health           JSON status: project count, last refresh, token expiry
  /opensearch.xml   OpenSearch description, to add quickopen-for-gitlab as a browser search engine
  /                 search box, the URLs to set in a launcher, and the OpenSearch link

Standard library only. Configuration through environment variables (see .env.example).
"""

import datetime as dt
import hmac
import json
import math
import os
import re
import threading
import time
import urllib.error
import urllib.parse
import urllib.request
from html import escape
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

__version__ = "1.2.1"

def env(name, default):
    """Environment variable, the default when unset or empty (hosting forms often send empty values)."""
    return os.environ.get(name, "").strip() or default


GITLAB_URL = env("GITLAB_URL", "https://gitlab.com").rstrip("/")
GITLAB_TOKEN = os.environ.get("GITLAB_TOKEN", "")
REFRESH_SECONDS = int(env("REFRESH_SECONDS", "3600"))
CACHE_PATH = env("CACHE_PATH", "/data/projects.json")
PORT = int(env("PORT", "8000"))
MEMBERSHIP = env("GITLAB_MEMBERSHIP", "true").lower() not in ("false", "0", "no")
MAX_RESULTS = int(env("MAX_RESULTS", "10"))
TOKEN_WARN_DAYS = int(env("TOKEN_WARN_DAYS", "14"))
# Remote mode: every endpoint lives under /k/<ACCESS_KEY>/, anything else is a 404 (except a
# bare /health for uptime checks). Launchers and browsers only call URLs, so the key is in the URL.
ACCESS_KEY = os.environ.get("ACCESS_KEY", "").strip()
KEY_PATTERN = re.compile(r"[A-Za-z0-9_-]{32,}")
# Public base URL (e.g. https://quickopen.example.com) for the URLs the service shows; by default
# it is taken from the request (Host and X-Forwarded-Proto).
PUBLIC_URL = os.environ.get("PUBLIC_URL", "").rstrip("/")
# Host names the service answers to. Anything else is refused, so a web page cannot read the
# project list through DNS rebinding (a hostile domain re-pointed to 127.0.0.1). Checked when
# ALLOWED_HOSTS is set or no access key is (local mode); in remote mode the key protects.
HOST_CHECK = "ALLOWED_HOSTS" in os.environ or not ACCESS_KEY
ALLOWED_HOSTS = {h.strip().lower() for h in
                 os.environ.get("ALLOWED_HOSTS", "127.0.0.1,localhost,[::1]").split(",") if h.strip()}
WARNING_PREFIX = "⚠ "
TOKEN_PAGE = "/-/user_settings/personal_access_tokens"
USAGE_PATH = os.environ.get("USAGE_PATH", os.path.join(os.path.dirname(CACHE_PATH), "usage.json"))


# --------------------------------------------------------------------------- matching

_SPLIT = re.compile(r"[/_\-.\s]+")
_CAMEL = re.compile(r"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])")


def words_of(text):
    """Split on separators and camelCase boundaries, lower-cased."""
    out = []
    for part in _SPLIT.split(text):
        out.extend(w.lower() for w in _CAMEL.split(part) if w)
    return out


class Project:
    __slots__ = ("path", "name", "web_url", "activity", "path_l", "name_l",
                 "name_words", "path_words", "name_acronym")

    def __init__(self, path, name, web_url, activity):
        self.path, self.name, self.web_url, self.activity = path, name, web_url, activity or ""
        self.path_l, self.name_l = path.lower(), name.lower()
        self.name_words = words_of(name)
        self.path_words = words_of(path)
        self.name_acronym = "".join(w[0] for w in self.name_words)

    def to_json(self):
        return {"path": self.path, "name": self.name, "web_url": self.web_url,
                "last_activity_at": self.activity}


def prefix_chain(term, words):
    """True if term is a concatenation of prefixes of words taken in order (words may be skipped).
    "pgs" and "paygatser" both match [payment, gateway, service, ...]."""
    memo = {}

    def rec(ti, wi):
        if ti == len(term):
            return True
        key = (ti, wi)
        if key in memo:
            return memo[key]
        result = False
        for k in range(wi, len(words)):
            w = words[k]
            for n in range(min(len(w), len(term) - ti), 0, -1):
                if w[:n] == term[ti:ti + n] and rec(ti + n, k + 1):
                    result = True
                    break
            if result:
                break
        memo[key] = result
        return result

    return rec(0, 0)


def subsequence_score(term, text):
    """0 if term is not a subsequence of text, else 1..99 (more adjacent letters, higher)."""
    pos, adjacent, last = 0, 0, -2
    for ch in term:
        pos = text.find(ch, pos)
        if pos < 0:
            return 0
        if pos == last + 1:
            adjacent += 1
        last, pos = pos, pos + 1
    return 1 + int(98 * adjacent / max(1, len(term) - 1))


def score_term(term, p):
    """Relevance of one query term for a project; 0 means no match."""
    if p.name_l == term or p.path_l == term:
        return 1000
    if p.name_l.startswith(term) or p.name_acronym.startswith(term):
        return 800
    if prefix_chain(term, p.name_words):
        return 650
    if any(w.startswith(term) for w in p.name_words):
        return 600
    if prefix_chain(term, p.path_words):
        return 450
    if term in p.name_l:
        return 350
    if term in p.path_l:
        return 250
    sub = subsequence_score(term, p.path_l)
    return 100 + sub if sub else 0


def usage_bonus(count):
    """0..49 for the projects you open most: reorders within a relevance tier, never across."""
    return min(49, int(15 * math.log2(1 + count))) if count else 0


def search(projects, query, limit=MAX_RESULTS, usage=None):
    """Projects matching every whitespace-separated term, by relevance (plus the bonus of the
    projects you open most) then recent activity."""
    usage = USAGE.counts if usage is None else usage
    terms = query.lower().split()
    if not terms:
        return []
    scored = []
    for p in projects:
        total = 0
        for t in terms:
            s = score_term(t, p)
            if not s:
                break
            total += s
        else:
            scored.append((total + usage_bonus(usage.get(p.path_l, 0)), p.activity, p))
    scored.sort(key=lambda x: x[2].path_l)
    scored.sort(key=lambda x: x[1], reverse=True)  # most recent activity first (ISO strings)
    scored.sort(key=lambda x: x[0], reverse=True)  # stable: relevance first
    return [(s, p) for s, _, p in scored[:limit]]


# --------------------------------------------------------------------------- GitLab

class Index:
    def __init__(self):
        self.lock = threading.Lock()
        self.projects = []
        self.refreshed_at = None
        self.last_error = None
        self.token_expires_at = None

    def set(self, projects, refreshed_at):
        with self.lock:
            self.projects, self.refreshed_at = projects, refreshed_at

    def snapshot(self):
        with self.lock:
            return self.projects


INDEX = Index()


class Usage:
    """How many times each project was opened through /go, kept in USAGE_PATH (local only)."""

    def __init__(self):
        self.lock = threading.Lock()
        self.counts = {}

    def load(self):
        try:
            with open(USAGE_PATH, encoding="utf-8") as f:
                self.counts = {k.lower(): int(v) for k, v in json.load(f).items()}
        except FileNotFoundError:
            pass
        except Exception as e:
            log(f"usage ignored: {e}")

    def record(self, path):
        with self.lock:
            counts = dict(self.counts)
            counts[path.lower()] = counts.get(path.lower(), 0) + 1
            self.counts = counts  # swap: searches read the dict without the lock
            try:
                tmp = USAGE_PATH + ".tmp"
                with open(tmp, "w", encoding="utf-8") as f:
                    json.dump(counts, f)
                os.replace(tmp, USAGE_PATH)
            except OSError as e:
                log(f"usage not saved: {e}")


USAGE = Usage()


def gitlab_get(path):
    req = urllib.request.Request(GITLAB_URL + "/api/v4/" + path,
                                 headers={"PRIVATE-TOKEN": GITLAB_TOKEN,
                                          "User-Agent": "quickopen-for-gitlab/" + __version__})
    with urllib.request.urlopen(req, timeout=30) as resp:
        return json.load(resp), resp.headers


def fetch_projects():
    projects, page = [], "1"
    while page:
        data, headers = gitlab_get(
            f"projects?membership={str(MEMBERSHIP).lower()}&simple=true&per_page=100"
            "&order_by=id&sort=asc&page=" + page)
        for d in data:
            projects.append(Project(d["path_with_namespace"], d["name"], d["web_url"],
                                    d.get("last_activity_at")))
        page = headers.get("X-Next-Page", "")
    return projects


def fetch_token_expiry():
    data, _ = gitlab_get("personal_access_tokens/self")
    return data.get("expires_at")


def load_cache():
    try:
        with open(CACHE_PATH, encoding="utf-8") as f:
            cache = json.load(f)
        projects = [Project(d["path"], d["name"], d["web_url"], d["last_activity_at"])
                    for d in cache["projects"]]
        INDEX.set(projects, cache["refreshed_at"])
        INDEX.token_expires_at = cache.get("token_expires_at")
        log(f"loaded {len(projects)} projects from cache ({cache['refreshed_at']})")
    except FileNotFoundError:
        log("no cache yet")
    except Exception as e:  # corrupt cache: ignore, the refresh rewrites it
        log(f"cache ignored: {e}")


def save_cache():
    tmp = CACHE_PATH + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump({"refreshed_at": INDEX.refreshed_at,
                   "token_expires_at": INDEX.token_expires_at,
                   "projects": [p.to_json() for p in INDEX.snapshot()]}, f)
    os.replace(tmp, CACHE_PATH)


def refresh():
    started = time.monotonic()
    try:
        try:
            INDEX.token_expires_at = fetch_token_expiry()
        except urllib.error.HTTPError as e:
            if e.code == 401:
                raise
            log(f"token expiry unavailable: HTTP {e.code}")
        projects = fetch_projects()
        INDEX.set(projects, now_iso())
        INDEX.last_error = None
        save_cache()
        log(f"refreshed {len(projects)} projects in {time.monotonic() - started:.1f}s")
    except urllib.error.HTTPError as e:
        INDEX.last_error = f"HTTP {e.code} from GitLab" + (" (token invalid or revoked)" if e.code == 401 else "")
        log("refresh failed: " + INDEX.last_error)
    except Exception as e:
        INDEX.last_error = f"{type(e).__name__}: {e}"
        log("refresh failed: " + INDEX.last_error)


def refresh_loop():
    while True:
        refresh()
        time.sleep(REFRESH_SECONDS)


def token_days_left():
    if not INDEX.token_expires_at:
        return None
    return (dt.date.fromisoformat(INDEX.token_expires_at) - dt.date.today()).days


def warning():
    """Text shown as the first suggestion when the service needs attention, else None."""
    if INDEX.last_error and "401" in INDEX.last_error:
        return WARNING_PREFIX + "gitlab-suggest: token invalid or revoked, renew it"
    days = token_days_left()
    if days is not None and days <= TOKEN_WARN_DAYS:
        return WARNING_PREFIX + f"gitlab-suggest: token expires in {days} days, renew it"
    return None


# --------------------------------------------------------------------------- HTTP

def host_allowed(host_header):
    host = (host_header or "").strip().lower()
    if host.startswith("["):
        host = host[:host.find("]") + 1]
    else:
        host = host.rsplit(":", 1)[0]
    return host in ALLOWED_HOSTS


def split_key(path):
    """Remote mode: ("/suggest", True) for "/k/<right key>/suggest", (path, False) otherwise."""
    if not path.startswith("/k/"):
        return path, False
    key, _, rest = path[3:].partition("/")
    if not hmac.compare_digest(key.encode(), ACCESS_KEY.encode()):
        return path, False
    return "/" + rest, True


OPENSEARCH_XML = """<?xml version="1.0" encoding="UTF-8"?>
<OpenSearchDescription xmlns="http://a9.com/-/spec/opensearch/1.1/">
  <ShortName>quickopen-for-gitlab</ShortName>
  <Description>Jump to a GitLab project ({gitlab})</Description>
  <InputEncoding>UTF-8</InputEncoding>
  <Url type="text/html" method="get" template="{base}/go?q={{searchTerms}}"/>
  <Url type="application/x-suggestions+json" method="get" template="{base}/suggest?q={{searchTerms}}"/>
</OpenSearchDescription>
"""

HOME_HTML = """<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8"><title>quickopen-for-gitlab</title>
<meta name="referrer" content="no-referrer">
<link rel="search" type="application/opensearchdescription+xml" title="quickopen-for-gitlab" href="{base}/opensearch.xml">
<style>body{{font:16px system-ui,sans-serif;max-width:46rem;margin:4rem auto;padding:0 1rem;line-height:1.5}}
input{{font:inherit;width:100%;padding:.5rem;box-sizing:border-box}}
code{{background:#8882;padding:.1rem .3rem;border-radius:4px;word-break:break-all}}</style></head>
<body><h1>quickopen-for-gitlab</h1>
<form action="{base}/go"><input name="q" autofocus placeholder="Jump to a project on {gitlab}"></form>
<p>{count} projects indexed.</p>
<h2>Add it to your launcher</h2>
<p>Search URL: <code>{base}/go?q={{query}}</code><br>
Suggestion URL: <code>{base}/suggest?q={{query}}</code></p>
<p>Browsers: add quickopen-for-gitlab as a search engine from the address bar.</p>
{remote_note}
</body></html>
"""

REMOTE_NOTE = "<p><strong>These URLs contain your access key: treat them like a password.</strong></p>"


class Handler(BaseHTTPRequestHandler):
    server_version = "quickopen-for-gitlab"

    def do_GET(self):
        if HOST_CHECK and not host_allowed(self.headers.get("Host")):
            self.send_error(403, "Host not allowed (set ALLOWED_HOSTS, or ACCESS_KEY to host it on a server)")
            return
        url = urllib.parse.urlsplit(self.path)
        path, keyed = split_key(url.path) if ACCESS_KEY else (url.path, True)
        if not keyed:
            if path == "/health":  # uptime checks, no details
                self.send_json({"status": "ok" if INDEX.snapshot() else "loading"},
                               status=200 if INDEX.snapshot() else 503)
            else:
                self.send_error(404)
            return
        if ACCESS_KEY and path == "/" and not url.path.endswith("/"):
            self.redirect(url.path + "/")
            return
        q = urllib.parse.parse_qs(url.query).get("q", [""])[0].strip()
        base = self.base_url() + (f"/k/{ACCESS_KEY}" if ACCESS_KEY else "")
        if path == "/":
            self.send_body(HOME_HTML.format(base=escape(base), gitlab=escape(GITLAB_URL),
                                            count=len(INDEX.snapshot()),
                                            remote_note=REMOTE_NOTE if ACCESS_KEY else ""),
                           "text/html; charset=utf-8")
        elif path == "/opensearch.xml":
            self.send_body(OPENSEARCH_XML.format(base=escape(base), gitlab=escape(GITLAB_URL)),
                           "application/opensearchdescription+xml")
        elif path == "/suggest":
            items = [p.path for _, p in search(INDEX.snapshot(), q)]
            w = warning()
            if w:
                items.insert(0, w)
            self.send_json([q, items])
        elif path == "/projects":
            self.send_json({"query": q, "warning": warning(),
                            "projects": [{"path": p.path, "name": p.name, "web_url": p.web_url}
                                         for _, p in search(INDEX.snapshot(), q)]})
        elif path == "/go":
            self.redirect(go_target(q))
        elif path == "/health":
            self.send_json({"version": __version__, "projects": len(INDEX.snapshot()),
                            "refreshed_at": INDEX.refreshed_at, "last_error": INDEX.last_error,
                            "token_expires_at": INDEX.token_expires_at,
                            "token_days_left": token_days_left(),
                            "projects_opened": len(USAGE.counts)},
                           status=200 if INDEX.snapshot() else 503)
        else:
            self.send_error(404)

    def base_url(self):
        if PUBLIC_URL:
            return PUBLIC_URL
        proto = (self.headers.get("X-Forwarded-Proto") or "http").split(",")[0].strip().lower()
        return ("https" if proto == "https" else "http") + "://" + (self.headers.get("Host") or "localhost")

    def send_json(self, obj, status=200):
        self.send_body(json.dumps(obj, ensure_ascii=False), "application/json; charset=utf-8", status)

    def send_body(self, text, content_type, status=200):
        body = text.encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", content_type)
        self.send_header("Referrer-Policy", "no-referrer")
        self.send_header("Content-Length", str(len(body)))
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(body)

    def redirect(self, location):
        self.send_response(302)
        self.send_header("Location", location)
        self.send_header("Referrer-Policy", "no-referrer")
        self.send_header("Content-Length", "0")
        self.end_headers()

    def log_message(self, fmt, *args):
        pass  # keep logs to refreshes; queries are not logged


def go_target(q):
    if not q or q.startswith(WARNING_PREFIX.strip()):
        return GITLAB_URL + (TOKEN_PAGE if q else "/")
    projects = INDEX.snapshot()
    ql = q.lower().strip("/")
    for p in projects:
        if p.path_l == ql:
            USAGE.record(p.path)
            return p.web_url
    results = search(projects, q, limit=2)
    if len(results) == 1 or (len(results) == 2 and results[0][0] > results[1][0]):
        USAGE.record(results[0][1].path)
        return results[0][1].web_url
    return GITLAB_URL + "/search?search=" + urllib.parse.quote(q)


def now_iso():
    return dt.datetime.now(dt.timezone.utc).isoformat(timespec="seconds")


def log(msg):
    print(f"{now_iso()} {msg}", flush=True)


def main():
    if not GITLAB_TOKEN:
        raise SystemExit("GITLAB_TOKEN is not set")
    if ACCESS_KEY and not KEY_PATTERN.fullmatch(ACCESS_KEY):
        raise SystemExit("ACCESS_KEY must be at least 32 characters of A-Z a-z 0-9 _ -; generate one with: "
                         "python -c \"import secrets; print(secrets.token_urlsafe(32))\"")
    if not MEMBERSHIP and urllib.parse.urlsplit(GITLAB_URL).hostname == "gitlab.com":
        raise SystemExit("GITLAB_MEMBERSHIP=false on gitlab.com would index every public project")
    load_cache()
    USAGE.load()
    threading.Thread(target=refresh_loop, daemon=True).start()
    log(f"quickopen-for-gitlab {__version__} listening on :{PORT}, {GITLAB_URL}, {'member' if MEMBERSHIP else 'all visible'} projects, "
        f"{'remote mode (access key set)' if ACCESS_KEY else 'local mode'}")
    ThreadingHTTPServer(("0.0.0.0", PORT), Handler).serve_forever()


if __name__ == "__main__":
    main()
