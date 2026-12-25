# Moderato.Files.FileSystem

Keeps the files of [Moderato.Files](Moderato.Files.md) in directories: a directory per container.

## Install
1. `<PackageReference Include="Moderato.Files.FileSystem" />` in the host.
2. `builder.AddModeratoFiles(files => files.UseFileSystem())`.

## Configure
|Setting (`Moderato:Files:FileSystem:…`)|Default|Meaning|
|-|-|-|
|`RootPath`|none, required|Directory that holds the containers, absolute or relative to the content root|
|`Accounts:<name>:RootPath`|—|The same for a named account|

## Rules
- No links: every container has `Delivery` `Stream`, otherwise the app does not start; `FileTransfer.DirectToStorage` goes through the app.
- Never a directory the web server serves (`wwwroot`).
- More than one instance of the app: a shared directory all of them reach.
- `<file>.<id>.tmp` = an upload in progress; one that stays after a crash can go.
- [ADR-0059](../../../../../../docs/adr/0059-backend-file-storage.md)
