# Hosting

|Profile|Backend|Data|Frontend|
|-|-|-|-|
|Stable, larger|App Service|Per project, often Azure SQL|Static Web App(s)|
|Small, ~€0/month|Container Apps, scale to zero (Functions later via `Moderato.Functions`)|Table Storage / Cosmos serverless|Static Web App(s)|

- Container Apps run the same minimal APIs as App Service. Jobs: Hangfire (or similar) in the app; triggers once on Functions.
- Central micro-frontend hosting: later.

## Local
- Aspire AppHost = single source; `aspire publish` generates Docker Compose (non-.NET users, CI/Playwright).
- Containers/emulators: SQL, Azurite, Cosmos emulator. User secrets; `DefaultAzureCredential`.
