#!/usr/bin/env bash
# Starts the local SQL Server (ADR-0017): the one installed in the devcontainer image, on a Docker host the one of
# compose.yaml. Writes the app's connection strings into its user secrets and prints the `export MODERATO_TEST_SQL=...`
# line. The sa password is generated once on this machine: per container, or into the git-ignored .env.
# In the devcontainer new shells pick the line up via ~/.moderato/test-sql.env.
#   eval "$(bash scripts/dev/start-sql.sh)"   start (idempotent)
#   bash scripts/dev/start-sql.sh --stop     stop
# A MODERATO_TEST_SQL supplied by the harness (sidecar, Azure SQL, host) wins: nothing is started, the app uses that server.
# MODERATO_SQL_MEMORY_MB (default 768) = max server memory; measured ≈ 0.45 GiB idle, ≈ 0.8 GiB under load.
set -euo pipefail

user_secrets_id=dotnet-ModeratoApp   # UserSecretsId in Directory.Build.props
database=moderatoapp
root="$(cd "$(dirname "${BASH_SOURCE[0]}")/../.." && pwd)"
data=/var/opt/mssql
env_file="$HOME/.moderato/test-sql.env"
password_file="$data/.moderato-sa-password"
running() { pgrep -x -r R,S,D sqlservr >/dev/null; }  # ignores zombies (PID 1 without init)
log() { echo "start-sql: $*" >&2; }
# Upper + lower + digit + symbol, as SQL Server requires.
new_password() { echo "Mo$(head -c 32 /dev/urandom | base64 | tr -dc 'A-Za-z0-9' | head -c 24)9!"; }
connection() { echo "Server=localhost,$1;User ID=sa;Password=$2;Encrypt=True;TrustServerCertificate=True"; }
# The app's own databases: Default for every one without a connection string of its own, Jobs for Hangfire.
save_for_app() {
  for name in Default Jobs; do
    dotnet user-secrets set "ConnectionStrings:$name" "${1%;};Database=$database" --id "$user_secrets_id" >&2
  done
}
query() { SQLCMDPASSWORD="$(cat "$password_file")" sqlcmd -S localhost -U sa -C -b -l 2 -Q "$1"; }

if [[ "${1:-}" == "--stop" ]]; then
  if [[ ! -x /opt/mssql/bin/sqlservr ]]; then
    cd "$root" && docker compose stop sql >&2
    exit 0
  fi
  if running; then
    query "SHUTDOWN WITH NOWAIT" >/dev/null 2>&1 || pkill -x sqlservr || true
    for _ in $(seq 1 60); do running || break; sleep 0.5; done
    pkill -9 -x sqlservr 2>/dev/null || true
    log "stopped."
  fi
  rm -f "$env_file"
  exit 0
fi

# MODERATO_TEST_SQL_SOURCE is set next to the value: one this script wrote is not a harness value.
if [[ -n "${MODERATO_TEST_SQL:-}" && "${MODERATO_TEST_SQL_SOURCE:-}" != @(in-image|compose) ]]; then
  log "MODERATO_TEST_SQL is supplied externally; starting nothing."
  save_for_app "$MODERATO_TEST_SQL"
  printf "export MODERATO_TEST_SQL='%s'\n" "$MODERATO_TEST_SQL"
  exit 0
fi

umask 077
if [[ ! -x /opt/mssql/bin/sqlservr ]]; then
  if ! docker compose version >/dev/null 2>&1; then
    log "no SQL Server in this image (arm64 or INSTALL_SQL_SERVER=false) and no Docker. Set MODERATO_TEST_SQL instead."
    exit 1
  fi
  cd "$root"
  if ! grep -qs '^SQL_PASSWORD=.' .env; then
    # A last line without a newline stays its own line.
    [[ ! -s .env || -z "$(tail -c 1 .env)" ]] || echo >> .env
    echo "SQL_PASSWORD=$(new_password)" >> .env
  fi
  docker compose up -d --wait sql >&2
  port="$(docker compose port sql 1433)"
  conn="$(connection "${port##*:}" "$(sed -n 's/^SQL_PASSWORD=//p' .env | tail -n 1)")"
  save_for_app "$conn"
  printf "export MODERATO_TEST_SQL='%s' MODERATO_TEST_SQL_SOURCE=compose\n" "$conn"
  exit 0
fi

if [[ ! -s "$password_file" ]]; then
  new_password > "$password_file"   # throwaway, per container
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

conn="$(connection 1433 "$(cat "$password_file")")"
save_for_app "$conn"
mkdir -p "$(dirname "$env_file")"
printf "export MODERATO_TEST_SQL='%s' MODERATO_TEST_SQL_SOURCE=in-image\n" "$conn" | tee "$env_file"
