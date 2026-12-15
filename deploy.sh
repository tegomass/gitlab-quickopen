#!/usr/bin/env bash
# Deploy quickopen-for-gitlab on this server behind Caddy (automatic HTTPS).
#   1. point a DNS name (A/AAAA record) at this server, open ports 80 and 443
#   2. ./deploy.sh
# Writes .env (mode 600) on the first run; later runs reuse it and just update and restart.
set -euo pipefail
cd "$(dirname "$0")"

die() { echo "error: $*" >&2; exit 1; }
command -v docker >/dev/null || die "Docker is not installed: https://docs.docker.com/engine/install/"
docker compose version >/dev/null 2>&1 || die "the Docker Compose plugin is missing"
command -v curl >/dev/null || die "curl is not installed"

get() { grep -E "^$1=" .env 2>/dev/null | tail -n 1 | cut -d= -f2- || true; }

if [[ -f .env && -n "$(get ACCESS_KEY)" && -n "$(get DOMAIN)" ]]; then
  echo "Using the existing .env (delete it to start over)."
else
  read -rp "Domain name pointing to this server (e.g. quickopen.example.com): " domain
  [[ "$domain" =~ ^[A-Za-z0-9.-]+$ ]] || die "invalid domain name"
  read -rp "GitLab URL [https://gitlab.com]: " gitlab_url
  gitlab_url=${gitlab_url:-https://gitlab.com}
  [[ "$gitlab_url" =~ ^https?:// ]] || die "the GitLab URL must start with https://"
  read -rsp "GitLab personal access token (read_api scope only, input hidden): " token; echo
  [[ -n "$token" ]] || die "a token is required"
  key=$(head -c 32 /dev/urandom | base64 | tr '+/' '-_' | tr -d '=\n')
  umask 077
  cat > .env <<EOF
DOMAIN=$domain
GITLAB_URL=$gitlab_url
GITLAB_TOKEN=$token
ACCESS_KEY=$key
GITLAB_MEMBERSHIP=true
REFRESH_SECONDS=3600
MAX_RESULTS=10
TOKEN_WARN_DAYS=14
EOF
  echo "Wrote .env"
fi

domain=$(get DOMAIN)
key=$(get ACCESS_KEY)
docker compose -f compose.vps.yaml pull --quiet caddy
if docker compose -f compose.vps.yaml pull --quiet app 2>/dev/null; then
  docker compose -f compose.vps.yaml up -d
else
  echo "Published image unavailable, building it from this folder."
  docker compose -f compose.vps.yaml up -d --build
fi

insecure=()
[[ "$domain" == localhost ]] && insecure=(-k)  # Caddy's own certificate for a local test
echo -n "Waiting for https://$domain (certificate and first project list)"
for _ in $(seq 1 60); do
  if curl -fsS "${insecure[@]}" --max-time 5 "https://$domain/health" >/dev/null 2>&1; then
    base="https://$domain/k/$key"
    cat <<EOF

quickopen-for-gitlab is up. These URLs contain your access key: treat them like a password.

  Home page       $base/
  Search URL      $base/go?q={query}
  Suggestion URL  $base/suggest?q={query}

Listary: Options > Features > Web Search > add an engine with the Search URL,
Suggestions: Custom, with the Suggestion URL. Browsers: open the home page and add
it as a search engine. Status: $base/health
EOF
    exit 0
  fi
  echo -n "."; sleep 5
done
echo
die "no answer from https://$domain/health after 5 minutes: check DNS, ports 80/443 and 'docker compose -f compose.vps.yaml logs'"
