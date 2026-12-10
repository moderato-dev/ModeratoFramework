#!/usr/bin/env bash
# Starts the SQL Server installed in the devcontainer image on demand (ADR-0017) and prints the
# `export MODERATO_TEST_SQL=...` line. New shells pick it up via ~/.moderato/test-sql.env.
#   eval "$(bash scripts/dev/start-sql.sh)"   start (idempotent)
#   bash scripts/dev/start-sql.sh --stop     stop
# A MODERATO_TEST_SQL supplied by the harness (sidecar, Azure SQL, host) wins: nothing is started.
# MODERATO_SQL_MEMORY_MB (default 768) = max server memory; measured ≈ 0.45 GiB idle, ≈ 0.8 GiB under load.
set -euo pipefail

data=/var/opt/mssql
env_file="$HOME/.moderato/test-sql.env"
password_file="$data/.moderato-sa-password"
running() { pgrep -x -r R,S,D sqlservr >/dev/null; }  # ignores zombies (PID 1 without init)
log() { echo "start-sql: $*" >&2; }
query() { SQLCMDPASSWORD="$(cat "$password_file")" sqlcmd -S localhost -U sa -C -b -l 2 -Q "$1"; }

if [[ "${1:-}" == "--stop" ]]; then
  if running; then
    query "SHUTDOWN WITH NOWAIT" >/dev/null 2>&1 || pkill -x sqlservr || true
    for _ in $(seq 1 60); do running || break; sleep 0.5; done
    pkill -9 -x sqlservr 2>/dev/null || true
    log "stopped."
  fi
  rm -f "$env_file"
  exit 0
fi

# MODERATO_TEST_SQL_SOURCE comes from test-sql.env: a value this script wrote is not a harness value.
if [[ -n "${MODERATO_TEST_SQL:-}" && "${MODERATO_TEST_SQL_SOURCE:-}" != "in-image" ]]; then
  log "MODERATO_TEST_SQL is supplied externally; not starting the in-image SQL Server."
  printf "export MODERATO_TEST_SQL='%s'\n" "$MODERATO_TEST_SQL"
  exit 0
fi

if [[ ! -x /opt/mssql/bin/sqlservr ]]; then
  log "SQL Server is not in this image (arm64 or INSTALL_SQL_SERVER=false). Set MODERATO_TEST_SQL instead."
  exit 1
fi

umask 077
if [[ ! -s "$password_file" ]]; then
  # Throwaway password, generated per container: upper + lower + digit + symbol.
  echo "Mo$(head -c 32 /dev/urandom | base64 | tr -dc 'A-Za-z0-9' | head -c 24)9!" > "$password_file"
fi

if ! running; then
  start=$(date +%s)
  # MSSQL_MEMORY_LIMIT_MB is floored at 2000 MB, so memory is capped with sp_configure below.
  ACCEPT_EULA=Y MSSQL_PID=Developer MSSQL_SA_PASSWORD="$(cat "$password_file")" \
    nohup /opt/mssql/bin/sqlservr >"$data/moderato-sqlservr.log" 2>&1 &
  for _ in $(seq 1 120); do
    sleep 0.5
    query "SELECT 1" >/dev/null 2>&1 && break
    running || { log "sqlservr exited; see $data/moderato-sqlservr.log"; exit 1; }
  done
  query "SELECT 1" >/dev/null 2>&1 || { log "not ready after 60 s; see $data/moderato-sqlservr.log"; exit 1; }
  query "EXEC sp_configure 'show advanced options', 1; RECONFIGURE;
         EXEC sp_configure 'max server memory (MB)', ${MODERATO_SQL_MEMORY_MB:-768}; RECONFIGURE;" >/dev/null
  log "ready in $(( $(date +%s) - start )) s."
fi

conn="Server=localhost,1433;User ID=sa;Password=$(cat "$password_file");Encrypt=True;TrustServerCertificate=True"
mkdir -p "$(dirname "$env_file")"
printf "export MODERATO_TEST_SQL='%s' MODERATO_TEST_SQL_SOURCE=in-image\n" "$conn" | tee "$env_file"
