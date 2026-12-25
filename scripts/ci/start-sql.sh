#!/usr/bin/env bash
# CI only: starts SQL Server in Docker with a random sa password generated for this run (no secret stored anywhere),
# waits until it accepts connections and exports MODERATO_TEST_SQL for the following steps ($GITHUB_ENV).
set -euo pipefail

port="${MODERATO_SQL_PORT:-1433}"
password="Mo$(head -c 32 /dev/urandom | base64 | tr -dc 'A-Za-z0-9' | head -c 24)9!"
echo "::add-mask::$password"

start() {
  docker run -d --name moderato-ci-sql -e ACCEPT_EULA=Y -e "MSSQL_SA_PASSWORD=$password" -e MSSQL_MEMORY_LIMIT_MB=2048 \
    -p "127.0.0.1:$port:1433" mcr.microsoft.com/mssql/server:2025-latest >/dev/null
}

start
crashes=0
for _ in $(seq 1 60); do
  if docker logs moderato-ci-sql 2>&1 | grep -q 'SQL Server is now ready for client connections'; then
    conn="Server=localhost,$port;User ID=sa;Password=$password;Encrypt=True;TrustServerCertificate=True"
    echo "MODERATO_TEST_SQL=$conn" >> "${GITHUB_ENV:-/dev/null}"
    echo "start-sql: ready on port $port"
    exit 0
  fi
  # SQL Server sometimes crashes while it starts on a runner (#505): one new container, not a rerun of the whole job.
  if [ "$(docker inspect -f '{{.State.Running}}' moderato-ci-sql)" = false ]; then
    crashes=$((crashes + 1))
    [ "$crashes" -gt 1 ] && break
    echo "start-sql: SQL Server crashed at start, starting it once more" >&2
    docker rm moderato-ci-sql >/dev/null
    start
  fi
  sleep "${MODERATO_SQL_POLL_SECONDS:-2}"
done

docker logs moderato-ci-sql >&2
echo "start-sql: SQL Server did not start" >&2
exit 1
