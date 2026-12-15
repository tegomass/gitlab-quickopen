<div align="center">

# gitlab-quickopen

**Jump to any GitLab project from your launcher or browser, in a few keystrokes.**<br>
Fuzzy, acronym-aware search suggestions for gitlab.com or your self-hosted GitLab, served locally.

[![CI](https://github.com/tegomass/gitlab-quickopen/actions/workflows/ci.yml/badge.svg)](https://github.com/tegomass/gitlab-quickopen/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/tegomass/gitlab-quickopen)](https://github.com/tegomass/gitlab-quickopen/releases/latest)
[![License: MIT](https://img.shields.io/github/license/tegomass/gitlab-quickopen)](LICENSE)
[![GitHub stars](https://img.shields.io/github/stars/tegomass/gitlab-quickopen?style=flat)](https://github.com/tegomass/gitlab-quickopen/stargazers)
[![Last commit](https://img.shields.io/github/last-commit/tegomass/gitlab-quickopen)](https://github.com/tegomass/gitlab-quickopen/commits/main)
<br>
![Python](https://img.shields.io/badge/Python-3.13-3776AB?logo=python&logoColor=white)
![Zero dependencies](https://img.shields.io/badge/dependencies-zero-brightgreen)
[![Docker image](https://img.shields.io/badge/ghcr.io-gitlab--quickopen-2496ED?logo=docker&logoColor=white)](https://github.com/tegomass/gitlab-quickopen/pkgs/container/gitlab-quickopen)
![Token: read-only](https://img.shields.io/badge/token-read__api_only-blueviolet)
![Runs locally](https://img.shields.io/badge/runs_on-127.0.0.1-555)

![gitlab-quickopen demo: typing pgs suggests Payment_Gateway_Service_Infrastructure first, then graph man, tfmod and web](docs/demo.gif)

</div>

## Why

Opening a GitLab project usually means a browser tab, GitLab's search box and the exact words of its name. gitlab-quickopen answers from your launcher or address bar as you type, and it understands how you remember projects:

| You type | You get | Because |
| --- | --- | --- |
| `pgs` | `Payment_Gateway_Service_Infrastructure` | acronym of the name |
| `paygatser` | `Payment_Gateway_Service_Infrastructure` | prefixes of consecutive words |
| `graph man` | `imaging/graphics-management` | several words, each a word prefix |
| `tfmod` | `platform/terraform-modules` | letters in order |
| `web` | the `web/` projects you touched last | ties go to the most recent activity |

It also learns: the projects you open most come first among equally good matches.

## Features

- **Fuzzy and acronym search** on project names and full paths, split on `/ _ - . space` and camelCase.
- **Ranked by relevance**, then by how often you open a project, then by recent activity.
- **Instant**: the project list is kept in memory (a few ms per query) and refreshed every hour.
- **Enter jumps straight to the project** when there is one best match, otherwise to GitLab search.
- **Read-only token**: needs only `read_api`, which can never write to GitLab.
- **Private**: listens on 127.0.0.1 only, refuses foreign `Host` headers (DNS rebinding), logs no queries, talks to nothing but your GitLab.
- **Token expiry warning** as the first suggestion, 14 days before your token expires.
- **One Python file, no dependencies**, in a small read-only, non-root container.

## Works with

gitlab-quickopen answers in the [OpenSearch suggestions](https://github.com/dewitt/opensearch/blob/master/mediawiki/Specifications/OpenSearch/Extensions/Suggestions/1.1/Draft%201.wiki) format (`["query", ["suggestion", ...]]`), so any tool that takes a custom suggestion URL can use it.

| Tool | Setup |
| --- | --- |
| [Listary](https://www.listary.com/) (Windows) | Options → Features → Web Search → add an engine.<br>URL: `http://127.0.0.1:8765/go?q={query}`<br>Suggestions: Custom, `http://127.0.0.1:8765/suggest?q={query}` |
| Firefox | Open `http://127.0.0.1:8765`, then add gitlab-quickopen from the address bar: the page advertises an OpenSearch engine (`/opensearch.xml`) with suggestions. |
| Chrome, Edge, Brave | Settings → Search engine → Manage search engines and site search → Site search → Add.<br>URL: `http://127.0.0.1:8765/go?q=%s`, shortcut e.g. `gl`. Enter jumps to the best match. |
| Anything else | Search URL `http://127.0.0.1:8765/go?q=…`, suggestion URL `http://127.0.0.1:8765/suggest?q=…` |

## Quick start

1. Create a GitLab personal access token with the **`read_api` scope only** and an expiry of up to a year: GitLab → Preferences (User settings) → Access tokens.
2. Get gitlab-quickopen and configure it:

   ```sh
   git clone https://github.com/tegomass/gitlab-quickopen.git
   cd gitlab-quickopen
   cp .env.example .env    # set GITLAB_TOKEN, and GITLAB_URL for a self-hosted GitLab
   ```

3. Start it, then check that it loaded your projects:

   ```sh
   docker compose up -d --build
   curl http://127.0.0.1:8765/health
   curl "http://127.0.0.1:8765/suggest?q=abc"
   ```

4. Add it to your launcher or browser (see [Works with](#works-with)).

It restarts with Docker. The first load takes one or two seconds per hundred projects; after that, suggestions come from the cache, even right after a restart.

**Published image:** `docker run -d --name gitlab-quickopen --restart unless-stopped --env-file .env -p 127.0.0.1:8765:8000 -v gitlab-quickopen:/data ghcr.io/tegomass/gitlab-quickopen:latest`

**Without Docker:** `GITLAB_TOKEN=... CACHE_PATH=./projects.json python app.py` (Python 3.13, nothing to install), port 8000.

## Configuration

Set in `.env`:

| Variable | Default | |
| --- | --- | --- |
| `GITLAB_URL` | `https://gitlab.com` | your GitLab, e.g. `https://gitlab.example.com` |
| `GITLAB_TOKEN` | (required) | personal access token, scope `read_api` |
| `GITLAB_MEMBERSHIP` | `true` | `false`: every project visible to you, internal ones included (refused on gitlab.com) |
| `HOST_PORT` | `8765` | port on 127.0.0.1 |
| `REFRESH_SECONDS` | `3600` | project list refresh interval |
| `MAX_RESULTS` | `10` | suggestions returned |
| `TOKEN_WARN_DAYS` | `14` | days before expiry when the warning suggestion appears |
| `ALLOWED_HOSTS` | `127.0.0.1,localhost,[::1]` | host names accepted in requests |

Self-hosted GitLab behind a private certificate authority: mount the CA bundle into the container and set `SSL_CERT_FILE` to its path.

## Endpoints

| Endpoint | Returns |
| --- | --- |
| `/suggest?q=pgs` | `["pgs", ["group/project", ...]]`, best first |
| `/go?q=...` | redirect to the project (exact path or single best match, counted as an open), else to GitLab search |
| `/health` | version, project count, last refresh, last error, token expiry (503 until the first list is loaded) |
| `/opensearch.xml` | OpenSearch description for browsers |
| `/` | a search box that advertises the OpenSearch description |

## How ranking works

For each word you type, the best of these, highest first:

1. exact name or path
2. name prefix, or prefix of the name's acronym (`pgs` → **P**ayment_**G**ateway_**S**ervice_Infrastructure)
3. prefixes of the name's words in order (`paygatser`)
4. word prefix in the name
5. prefixes of the path's words in order
6. substring of the name, then of the path
7. letters in order in the path, adjacent letters scoring higher

Several words must all match. Within the same level, the projects you open most through `/go` come first (a small bonus that never lifts a project above a better match), then the most recent activity. Open counts are stored in `usage.json` on the `cache` volume and never leave your machine; reset them with `docker compose exec gitlab-quickopen rm /data/usage.json` and a restart.

## Security

- The token needs `read_api` only. It cannot write anything, but it can read whatever you can read through the API, code included: keep `.env` private and give the token an expiry. GitLab may tick the `self_rotate` scope by default; untick it if you do not want the token to be able to replace itself.
- The port is bound to 127.0.0.1, and requests with any other `Host` header are refused, so a web page cannot read your project list through DNS rebinding.
- Queries are not logged.

## Development

```sh
python -m unittest -v test_app    # no install needed
```

The demo GIF is drawn from sample projects with the real ranking code: `pip install pillow`, then `python docs/make_demo.py`.

## Contributing

Bug reports, ideas and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).

## License

[MIT](LICENSE)
