#!/usr/bin/env bash
# Runs once after the devcontainer is created (ADR-0017). Not used by the harness.
set -euo pipefail

# Named volumes are created root-owned.
sudo chown dev:dev node_modules /home/dev/.nuget/packages

dotnet --version
node --version
pnpm --version
echo "SQL Server for integration tests: eval \"\$(bash scripts/dev/start-sql.sh)\""
