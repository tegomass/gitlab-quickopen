<div align="center">

# quickopen-for-gitlab

**Jump to any GitLab™ project from your launcher or browser, in a few keystrokes.**<br>
Fuzzy, acronym-aware search suggestions for gitlab.com or your self-hosted GitLab, served from your PC or your own server.

<sub>Not affiliated, endorsed, sponsored, or approved with or by GitLab Inc. GITLAB is a trademark of GitLab Inc. in the United States and other countries and regions.</sub>

[![CI](https://github.com/tegomass/quickopen-for-gitlab/actions/workflows/ci.yml/badge.svg)](https://github.com/tegomass/quickopen-for-gitlab/actions/workflows/ci.yml)
[![Release](https://img.shields.io/github/v/release/tegomass/quickopen-for-gitlab)](https://github.com/tegomass/quickopen-for-gitlab/releases/latest)
[![License: MIT](https://img.shields.io/github/license/tegomass/quickopen-for-gitlab)](LICENSE)
[![GitHub stars](https://img.shields.io/github/stars/tegomass/quickopen-for-gitlab?style=flat)](https://github.com/tegomass/quickopen-for-gitlab/stargazers)
[![Last commit](https://img.shields.io/github/last-commit/tegomass/quickopen-for-gitlab)](https://github.com/tegomass/quickopen-for-gitlab/commits/main)
<br>
![Python](https://img.shields.io/badge/Python-3.13-3776AB?logo=python&logoColor=white)
![Zero dependencies](https://img.shields.io/badge/dependencies-zero-brightgreen)
[![Docker image](https://img.shields.io/badge/ghcr.io-quickopen--for--gitlab-2496ED?logo=docker&logoColor=white)](https://github.com/tegomass/quickopen-for-gitlab/pkgs/container/quickopen-for-gitlab)
![Token: read-only](https://img.shields.io/badge/token-read__api_only-blueviolet)
![Runs locally or on your server](https://img.shields.io/badge/runs_on-localhost_|_your_server-555)

[![Deploy to Render](https://render.com/images/deploy-to-render-button.svg)](https://render.com/deploy?repo=https://github.com/tegomass/quickopen-for-gitlab)

![quickopen-for-gitlab demo: typing pgs suggests Payment_Gateway_Service_Infrastructure first, then graph man, tfmod and web](docs/demo.gif)

</div>

## Why

Opening a GitLab project usually means a browser tab, GitLab's search box and the exact words of its name. quickopen-for-gitlab answers from your launcher or address bar as you type, and it understands how you remember projects:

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
- **Private**: on your PC it listens on 127.0.0.1 only and refuses foreign `Host` headers (DNS rebinding); on a server it answers only behind a secret access key, over HTTPS. No query logs, no calls to anything but your GitLab.
- **PowerToys Command Palette extension**: results as you type, with or without the service (it can read GitLab directly, token in Windows Credential Manager).
- **Runs anywhere**: a local Docker container, any VPS with one command (`./deploy.sh`, automatic HTTPS), or Render with one click.
- **Token expiry warning** as the first suggestion, 14 days before your token expires.
- **One Python file, no dependencies**, in a small read-only, non-root container.

## Works with

quickopen-for-gitlab answers in the [OpenSearch suggestions](https://github.com/dewitt/opensearch/blob/master/mediawiki/Specifications/OpenSearch/Extensions/Suggestions/1.1/Draft%201.wiki) format (`["query", ["suggestion", ...]]`), so any tool that takes a custom suggestion URL can use it.

| Tool | Setup |
| --- | --- |
| [PowerToys Command Palette](https://learn.microsoft.com/windows/powertoys/command-palette/overview) (Windows) | Install **Quick Open for GitLab** from the Microsoft Store. It uses this service (default: `http://127.0.0.1:8765`), or reads GitLab directly with its own token: no Docker needed. See [extensions/cmdpal](extensions/cmdpal/README.md). |
| [Listary](https://www.listary.com/) (Windows) | Options → Features → Web Search → add an engine.<br>URL: `http://127.0.0.1:8765/go?q={query}`<br>Suggestions: Custom, `http://127.0.0.1:8765/suggest?q={query}` |
| Firefox | Open `http://127.0.0.1:8765`, then add quickopen-for-gitlab from the address bar: the page advertises an OpenSearch engine (`/opensearch.xml`) with suggestions. |
| Chrome, Edge, Brave | Settings → Search engine → Manage search engines and site search → Site search → Add.<br>URL: `http://127.0.0.1:8765/go?q=%s`, shortcut e.g. `gl`. Enter jumps to the best match. |
| Anything else | Search URL `http://127.0.0.1:8765/go?q=…`, suggestion URL `http://127.0.0.1:8765/suggest?q=…` |

## Quick start

1. Create a GitLab personal access token with the **`read_api` scope only** and an expiry of up to a year: GitLab → Preferences (User settings) → Access tokens.
2. Get quickopen-for-gitlab and configure it:

   ```sh
   git clone https://github.com/tegomass/quickopen-for-gitlab.git
   cd quickopen-for-gitlab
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

**Published image:** `docker run -d --name quickopen-for-gitlab --restart unless-stopped --env-file .env -p 127.0.0.1:8765:8000 -v quickopen-for-gitlab:/data ghcr.io/tegomass/quickopen-for-gitlab:latest`

**Without Docker:** `GITLAB_TOKEN=... CACHE_PATH=./projects.json python app.py` (Python 3.13, nothing to install), port 8000.

## Host it on a server

Rather not run Docker on your PC? Host quickopen-for-gitlab on a server and use it from every machine. Launchers and browsers can only call a URL, without a password or header, so a server instance answers only under a secret path: `https://quickopen.example.com/k/<access key>/suggest?q=…`. Anything else gets a 404.

### Any VPS, with automatic HTTPS

Needs a Linux server with Docker and the Compose plugin, ports 80 and 443 open, and a DNS name pointing to it.

```sh
git clone https://github.com/tegomass/quickopen-for-gitlab.git
cd quickopen-for-gitlab
./deploy.sh
```

`deploy.sh` asks for the domain, your GitLab URL and token (hidden), generates the access key, writes `.env` (readable by you only) and starts quickopen-for-gitlab behind [Caddy](https://caddyserver.com/), which gets and renews a Let's Encrypt certificate by itself (`compose.vps.yaml`). It then prints your search and suggestion URLs. Run it again to update: it keeps `.env`, pulls the new image and restarts.

### Render, in one click

[![Deploy to Render](https://render.com/images/deploy-to-render-button.svg)](https://render.com/deploy?repo=https://github.com/tegomass/quickopen-for-gitlab)

Fill in `GITLAB_URL`, `GITLAB_TOKEN` and `ACCESS_KEY` (generate one with `python -c "import secrets; print(secrets.token_urlsafe(32))"`), then open `https://<your-service>.onrender.com/k/<ACCESS_KEY>/` for your URLs. On Render's free plan the service sleeps after 15 minutes without requests: the first suggestion after a pause takes a while, and the project list is reloaded from GitLab (a few seconds). A paid instance stays awake.

### Anywhere else

Run the image `ghcr.io/tegomass/quickopen-for-gitlab:1` (port 8000) behind any HTTPS reverse proxy, with `ACCESS_KEY` set. The proxy should pass `Host` and `X-Forwarded-Proto`, or set `PUBLIC_URL`. Mount `/data` to keep the project cache and open counts across restarts.

Your URLs: open `https://<your host>/k/<ACCESS_KEY>/`, the page lists them ready to copy.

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
| `ALLOWED_HOSTS` | `127.0.0.1,localhost,[::1]` | host names accepted in requests (checked in local mode, or whenever set) |
| `ACCESS_KEY` | (none) | server mode: every endpoint moves under `/k/<ACCESS_KEY>/`; 32+ characters of `A-Z a-z 0-9 _ -` |
| `PUBLIC_URL` | from the request | base URL shown in the pages, e.g. `https://quickopen.example.com` |
| `DOMAIN` | (none) | `compose.vps.yaml` only: the name Caddy gets a certificate for |

Self-hosted GitLab behind a private certificate authority: mount the CA bundle into the container and set `SSL_CERT_FILE` to its path.

## Endpoints

On a server, all of these are under `/k/<ACCESS_KEY>`, except a bare `/health` that only answers `{"status": "ok"}` for uptime monitors.

| Endpoint | Returns |
| --- | --- |
| `/suggest?q=pgs` | `["pgs", ["group/project", ...]]`, best first |
| `/projects?q=pgs` | `{"query", "warning", "projects": [{"path", "name", "web_url"}, ...]}`, best first (used by the Command Palette extension) |
| `/go?q=...` | redirect to the project (exact path or single best match, counted as an open), else to GitLab search |
| `/health` | version, project count, last refresh, last error, token expiry (503 until the first list is loaded) |
| `/opensearch.xml` | OpenSearch description for browsers |
| `/` | a search box, the URLs to set in your launcher, and the OpenSearch link |

## How ranking works

For each word you type, the best of these, highest first:

1. exact name or path
2. name prefix, or prefix of the name's acronym (`pgs` → **P**ayment_**G**ateway_**S**ervice_Infrastructure)
3. prefixes of the name's words in order (`paygatser`)
4. word prefix in the name
5. prefixes of the path's words in order
6. substring of the name, then of the path
7. letters in order in the path, adjacent letters scoring higher

Several words must all match. Within the same level, the projects you open most through `/go` come first (a small bonus that never lifts a project above a better match), then the most recent activity. Open counts are stored in `usage.json` on the `cache` volume and never leave your machine; reset them with `docker compose exec quickopen-for-gitlab rm /data/usage.json` and a restart.

## Security

- The token needs `read_api` only. It cannot write anything, but it can read whatever you can read through the API, code included: keep `.env` private and give the token an expiry. GitLab may tick the `self_rotate` scope by default; untick it if you do not want the token to be able to replace itself.
- **On your PC**, the port is bound to 127.0.0.1, and requests with any other `Host` header are refused, so a web page cannot read your project list through DNS rebinding.
- **On a server**, the token lives on that server, and anyone who has your URL can list your projects and see your open counts (not your code). Treat the URL like a password, serve it over HTTPS only, and if it leaks, set a new `ACCESS_KEY` and restart. The key is compared in constant time, pages send no `Referer`, and the Caddy setup keeps no access log, since URLs contain the key.
- One instance serves one GitLab user: everyone with the URL sees that user's projects. Give each person their own instance.
- Queries are not logged.

## Development

```sh
python -m unittest -v test_app    # no install needed
```

The demo GIF is drawn from sample projects with the real ranking code: `pip install pillow`, then `python docs/make_demo.py`.

The Command Palette extension (C#) lives in [extensions/cmdpal](extensions/cmdpal/README.md). Its ranking is a port of `app.py`: both are tested against the same cases, [tests/ranking_cases.json](tests/ranking_cases.json) (`python tests/make_ranking_cases.py` regenerates them, on purpose only).

## Contributing

Bug reports, ideas and pull requests are welcome. See [CONTRIBUTING.md](CONTRIBUTING.md).

## Privacy

No telemetry, no account, nothing sent anywhere but your GitLab: see [PRIVACY.md](PRIVACY.md).

## Trademark

quickopen-for-gitlab is an independent open-source project. It is not affiliated, endorsed, sponsored, or approved with or by GitLab Inc. GITLAB is a trademark of GitLab Inc. in the United States and other countries and regions.

## License

[MIT](LICENSE)
