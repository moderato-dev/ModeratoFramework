# Moderato.Modules.Files

The central files module (ADR-0059): keeps the file records of the modules you list in its own `files` schema, scans their uploads and cleans up every night (02:23 UTC, job `files.clean-up`). It has no endpoints: uploads and downloads stay in the owning modules.

## Install
1. `<PackageReference Include="Moderato.Modules.Files" />` in the host.
2. `builder.AddFilesModule(files => files.UsedBy("events").UseSqlServerConnectionString("Files", fallbackName: "Default"))`.
3. Each listed module: `files.StoredIn("files")` ([Moderato.EntityFrameworkCore.Files](Moderato.EntityFrameworkCore.Files.md)).
4. Migration: `.AddFiles()` in the app's Migrator ([Moderato.Modules.Files.Migrations](Moderato.Modules.Files.Migrations.md)).
5. The host has messaging, jobs, auditing, a storage adapter and a scanner. List `files` in `AuditedModules(...)`: uploads, pick-ups and deletions are its records.

## Use
|API|Meaning|
|-|-|
|`UsedBy(modules)`|The modules that keep their files here, at least one|
|`UseSqlServerConnectionString(name, sqlServer?, fallbackName?)`|Its database, read when the first `DbContext` is built|
|`FilesModule.ModuleName`|`files`|

Central or per module? Central: one table, one cleanup, one migration. Per module: a module that must be able to move out with its own files. Code of handlers is the same.

## Rules
- A module never references this package, only the host does.
- [Files](../../dotnet-backend/references/files.md) · [ADR-0059](../../../../../../docs/adr/0059-backend-file-storage.md)
