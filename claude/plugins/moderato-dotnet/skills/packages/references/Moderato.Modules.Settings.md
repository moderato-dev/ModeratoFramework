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
|Refresh fails|Keeps the last known values, logs, tries again|
|Correction after a tighter limit|Job `settings.correct-values`, every 5 minutes: changes only values that do not fit, in the scope of their tenant, audited with the admin who asked. A result the settings class refuses is logged and skipped; the value in use stays within the limit|
|No jobs runtime|The host does not start|
|Not built|Secrets (#364), admin screens (#365)|

## Rules
- [Settings](../../dotnet-backend/references/settings.md)
- [Audit](../../dotnet-backend/references/audit.md)
