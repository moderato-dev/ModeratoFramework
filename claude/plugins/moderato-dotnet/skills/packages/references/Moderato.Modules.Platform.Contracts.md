# Moderato.Modules.Platform.Contracts

For clients of the platform module ([Moderato.Modules.Platform](Moderato.Modules.Platform.md)): the wire types, the error and the permissions.

## Install
1. `<PackageReference Include="Moderato.Modules.Platform.Contracts" />` in a client; arrives in the host with the module.
2. Nothing to register.

## Use
```csharp
// Roles: platform only; seeing content is its own right (src/dotnet/Modules/Platform/Moderato.Modules.Platform.Contracts/PlatformPermissions.cs)
.AddRole<PlatformRole>()   // Levels = RoleLevels.App; Permissions = PlatformPermissions.All
```

|Type|Meaning|
|-|-|
|`PlatformPermissions`|`DeadLettersRead` (`platform.dead-letters.read`) · `DeadLettersContent` · `DeadLettersReplay` · `DeadLettersDiscard`; `All`|
|`DeadLetterKind`|`Message` · `Job` (JSON string)|
|`DeadLettersQuery`|`PageRequest` + `Kind?`, `Search?`|
|`DeadLetterListItem`|`Kind`, `Id`, `Type`, `At`, `Error` (summary), `Attempts`, `Source`, `TenantId?`|
|`DeadLetterRef`|`Kind`, `Id`: the body of content, replay and discard|
|`DeadLetterContentResponse`|`Kind`, `Id`, `Error` (full), `Body` (JSON)|
|`DeadLetterNotFoundError`|`platform.dead-letter-not-found` (404)|

## Rules
- A permission per action; give `content`, `replay` and `discard` only to people who need them.
