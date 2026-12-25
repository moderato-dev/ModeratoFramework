# Moderato.Modules.Settings

Optional module (ADR-0058) that stores the platform and tenant values, limits and locks of the settings modules define with [Moderato.Settings](Moderato.Settings.md), in its own schema `settings`. No endpoints: each module has its own.

## Install
1. `<PackageReference Include="Moderato.Modules.Settings" />` in the host; modules never reference it.
2. `builder.AddSettingsModule(s => s.UseSqlServerConnectionString("Settings", fallbackName: "Default"))`; the host needs messaging, jobs and authentication.
3. `SettingsModule.ModuleName` in the audit module's `AuditedModules(...)`.
4. Migration: `.AddSettings()` in the app's Migrator ([Moderato.Modules.Settings.Migrations](Moderato.Modules.Settings.Migrations.md)).

## Use
|API|Meaning|
|-|-|
|`AddSettingsModule(Action<SettingsModuleBuilder>)`|Registers the module `settings`|
|`UseSqlServer(connectionString, sqlServer?)`|The module's database (one of these two is required)|
|`UseSqlServerConnectionString(name, sqlServer?, fallbackName?)`|Same, the connection string read when the DbContext is first built|
|`UseDatabaseSecretStore()`|Keeps secret settings encrypted in the module's database (below)|
|`SettingsModule.ModuleName` · `AuditedEntityType` · `AuditedLimitEntityType`|`settings` · `setting` · `setting-limit`|
|`SettingsTables`|Schema and table names|

## Configure
|Setting (`Moderato:Settings:Refresh`)|Default|Meaning|
|-|-|-|
|`IsEnabled`|`true`|Load the stored values before the host starts and follow them. `false`: a host without its database|
|`Interval`|`00:00:05`|How often an instance asks whether another one changed a value|

## Behaviour
|Case|Result|
|-|-|
|Start|All stored values are in memory before the first request; database unreachable → the host does not start|
|Change|Checked against the newest limits and locks, saved with its audit record and a higher revision in one transaction; this instance uses it at once|
|Other instances|Read the revision (one row) every `Interval`, load the values when it moved|
|A secret changes|The value goes to the secret store before the commit: when the store fails or the request is cancelled, the change rolls back and secrets already written are restored. Not restored: a failed commit or a stopped process, or a store that refuses the restore (logged as an error): set the secret again|
|Refresh fails|Keeps the last known values, logs, tries again|
|Correction after a tighter limit|Job `settings.correct-values`, every 5 minutes: changes only values that do not fit, in the scope of their tenant, audited as `system:job:settings.correct-values`, triggered by the admin who asked. Chosen twice before it ran: the last choice counts. A result the settings class refuses is logged and skipped; the value in use stays within the limit|
|No jobs runtime|The host does not start|
|Admin screens|Built by each module in the settings places of the shell ([settings-screens.md](../../../../moderato-react/skills/react-frontend/references/settings-screens.md))|

## Secrets in the database
For a host without a vault. ASP.NET Core Data Protection encrypts the values; its key ring decides how safe they are.

```csharp
builder.AddSettingsModule(s => s.UseSqlServerConnectionString("Settings", fallbackName: "Default").UseDatabaseSecretStore());
builder.Services.AddDataProtection()
    .SetApplicationName("shop")                                  // the same in every host, never changed
    .PersistKeysToFileSystem(new DirectoryInfo(keyRingPath))     // shared by all instances, outside the database
    .ProtectKeysWithCertificate(certificate);                    // or .ProtectKeysWithDpapi() on Windows
```
- The host does not start when the key ring has no stated place, lies in a database, is unencrypted, or still holds a key from before it was protected.
- Back up the key ring and the certificate, apart from the database: without them the secrets are lost and must be set again.
- A new certificate: keep the old one with `.UnprotectKeysWithAnyCertificate(old)`.
- Development: the certificate of `dotnet dev-certs https`.

## Rules
- [Settings](../../dotnet-backend/references/settings.md) · [Secret settings](../../dotnet-backend/references/settings-secrets.md)
- [Audit](../../dotnet-backend/references/audit.md)
