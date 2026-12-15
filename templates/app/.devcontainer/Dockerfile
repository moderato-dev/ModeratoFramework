# Moderato devcontainer image (ADR-0017).
# Everything a harness needs lives here, not in devcontainer.json: an Azure Container Apps Job runs this
# image as-is (`docker build .devcontainer`). No Docker daemon inside. SQL Server is installed but only
# started on demand: `eval "$(bash scripts/dev/start-sql.sh)"`.
ARG DOTNET_SDK_VERSION=11.0.101
ARG NODE_VERSION=26.15.0

FROM mcr.microsoft.com/dotnet/sdk:${DOTNET_SDK_VERSION} AS dotnet
FROM node:${NODE_VERSION}-trixie-slim AS node

# SQL Server 2025 ships for Ubuntu 24.04 only; the .NET and Node binaries are portable.
FROM ubuntu:24.04

ARG PNPM_VERSION=9.15.9
ARG COREPACK_VERSION=0.37.0
# false = image without SQL Server (948 MB instead of 2.43 GB); the harness then supplies MODERATO_TEST_SQL.
ARG INSTALL_SQL_SERVER=true
ARG TARGETARCH

ENV DEBIAN_FRONTEND=noninteractive \
    DOTNET_ROOT=/usr/share/dotnet \
    DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    COREPACK_HOME=/usr/local/share/corepack \
    COREPACK_ENABLE_DOWNLOAD_PROMPT=0 \
    MODERATO_ARTIFACTS_PATH=/home/dev/.moderato/artifacts \
    PATH=/usr/share/dotnet:/home/dev/.dotnet/tools:/opt/mssql/bin:/opt/mssql-tools18/bin:$PATH

# Base tools + .NET runtime dependencies (no PowerShell, no Docker).
RUN apt-get update \
 && apt-get install -y --no-install-recommends \
      ca-certificates curl git gnupg less openssh-client procps sudo tzdata unzip xz-utils \
      libatomic1 libicu74 libssl3t64 libstdc++6 zlib1g \
 && rm -rf /var/lib/apt/lists/* \
 && git config --system --add safe.directory '*'

COPY --from=dotnet /usr/share/dotnet /usr/share/dotnet
COPY --from=node /usr/local/bin/node /usr/local/bin/node
COPY --from=node /usr/local/lib/node_modules/npm /usr/local/lib/node_modules/npm

# Node >= 25 no longer bundles corepack: install it, then pin pnpm.
RUN ln -s ../lib/node_modules/npm/bin/npm-cli.js /usr/local/bin/npm \
 && ln -s ../lib/node_modules/npm/bin/npx-cli.js /usr/local/bin/npx \
 && npm install -g corepack@${COREPACK_VERSION} \
 && corepack enable pnpm \
 && corepack install -g pnpm@${PNPM_VERSION} \
 && chmod -R a+rX "$COREPACK_HOME" \
 && npm cache clean --force

# SQL Server 2025 Developer edition (free for dev/test) + sqlcmd (mssql-tools18); amd64 only.
# TARGETARCH is only set by BuildKit; the classic builder leaves it empty, so fall back to the image's own architecture.
RUN arch="${TARGETARCH:-$(dpkg --print-architecture)}"; \
    if [ "$INSTALL_SQL_SERVER" = "true" ] && [ "$arch" != "amd64" ]; then \
      echo "SQL Server skipped: no packages for $arch (use Testcontainers or MODERATO_TEST_SQL)"; \
    fi; \
    if [ "$INSTALL_SQL_SERVER" = "true" ] && [ "$arch" = "amd64" ]; then \
      curl -fsSL https://packages.microsoft.com/keys/microsoft.asc | gpg --dearmor -o /usr/share/keyrings/microsoft-prod.gpg \
   && curl -fsSL https://packages.microsoft.com/config/ubuntu/24.04/mssql-server-2025.list -o /etc/apt/sources.list.d/mssql-server-2025.list \
   && curl -fsSL https://packages.microsoft.com/config/ubuntu/24.04/prod.list -o /etc/apt/sources.list.d/microsoft-prod.list \
   && apt-get update \
   && ACCEPT_EULA=Y apt-get install -y --no-install-recommends mssql-server mssql-tools18 unixodbc \
   && rm -rf /var/lib/apt/lists/* /var/opt/mssql/* \
   && mkdir -p /var/opt/mssql; \
    fi

# Non-root user `dev` (uid 1000, devcontainer updates it to the host uid); sudo for ad-hoc packages.
RUN userdel -r ubuntu \
 && useradd -m -u 1000 -s /bin/bash dev \
 && echo 'dev ALL=(ALL) NOPASSWD:ALL' > /etc/sudoers.d/dev \
 && mkdir -p /home/dev/.moderato /home/dev/.nuget/packages \
 && chown -R dev:dev /home/dev \
 && if [ -d /var/opt/mssql ]; then chown -R dev:dev /var/opt/mssql; fi \
 && hook='if [ -f "$HOME/.moderato/test-sql.env" ]; then . "$HOME/.moderato/test-sql.env"; fi' \
 && echo "$hook" >> /etc/bash.bashrc \
 && echo "$hook" > /etc/profile.d/moderato.sh

USER dev
WORKDIR /home/dev
