#!/usr/bin/env bash
# Starts Mailpit, the mail catcher of the devcontainer image (ADR-0070), on demand and prints the addresses.
#   eval "$(bash scripts/dev/start-mailpit.sh)"   start (idempotent)
#   bash scripts/dev/start-mailpit.sh --stop      stop
# SMTP on localhost:1025 (Moderato:Mail:Smtp:Host/Port, IsDevCatcher=true), web UI and API on http://localhost:8025.
# On a Docker host `docker compose up -d mailpit` does the same.
set -euo pipefail

running() { pgrep -x mailpit >/dev/null; }

if [[ "${1:-}" == "--stop" ]]; then
  pkill -x mailpit || true
  exit 0
fi

command -v mailpit >/dev/null || { echo "start-mailpit: mailpit is not in this image; use docker compose up -d mailpit." >&2; exit 1; }
if ! running; then
  mkdir -p "$HOME/.moderato"
  nohup mailpit --smtp 127.0.0.1:1025 --listen 127.0.0.1:8025 >"$HOME/.moderato/mailpit.log" 2>&1 &
  for _ in $(seq 1 40); do
    curl -fs http://127.0.0.1:8025/livez >/dev/null 2>&1 && break
    sleep 0.25
  done
fi

echo "export MODERATO_MAILPIT_SMTP='localhost:1025' MODERATO_MAILPIT_API='http://localhost:8025'"
