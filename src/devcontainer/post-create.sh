#!/usr/bin/env bash
# Runs once after a devcontainer is created (ADR-0017; postCreateCommand in the image's devcontainer.metadata label).
# Not used by a harness.
set -euo pipefail

# A named volume over a path missing from the image (node_modules in the workspace) is created root-owned.
for dir in node_modules /home/dev/.nuget/packages /home/dev/.pnpm-store "$MODERATO_ARTIFACTS_PATH"; do
  if [ -d "$dir" ]; then
    sudo chown dev:dev "$dir"
  fi
done

dotnet --version
node --version
echo "SQL Server for integration tests: eval \"\$(bash scripts/dev/start-sql.sh)\""
