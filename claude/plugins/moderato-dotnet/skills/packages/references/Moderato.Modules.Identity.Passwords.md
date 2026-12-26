# Moderato.Modules.Identity: stored passwords

Part of [Moderato.Modules.Identity](Moderato.Modules.Identity.md), for local accounts. An app without them has nothing to do.

A password is stored as an Argon2id hash with a salt per user and the app's **pepper**: a secret outside the database, so that a stolen database alone cracks nothing. Its version stands in the hash (`…keyid=v1$…`).

## Set the pepper
One per app and environment, 32 characters or more: `openssl rand -base64 32`. The host with local sign-in does not start without it, nor does the Migrator add the first admin; both need the same one.
```csharp
if (builder.Environment.IsDevelopment())   // generated into the user secrets; elsewhere it would keep requiring v1
    builder.AddModeratoSharedSecret(IdentityModuleBuilder.PasswordPepperKey);
if (builder.Configuration["KeyVaultUri"] is { Length: > 0 } vault)   // Azure: secret Moderato--Identity--Passwords--Peppers--v1
    builder.Configuration.AddAzureKeyVault(new Uri(vault), new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));
```
- `AddAzureKeyVault`: package `Azure.Extensions.AspNetCore.Configuration.Secrets`, role Key Vault Secrets User; add it before the lines that read the settings. Another store: its own configuration provider, or an environment variable (`Moderato__Identity__Passwords__Peppers__v1`).
- The Migrator reads environment variables: the runner takes the pepper from the vault. Locally: start the host once first, it generates the pepper.
- Tests: `ModeratoWebApplicationFactory` sets a new `v1` per run.
- **Losing the pepper = everybody resets their password.** Back it up apart from the database: a vault with purge protection, and a copy in the password safe of the team (`az keyvault secret backup`, or write it down once).

## Change the pepper
After a leak, or when somebody who knew it leaves:
1. Add `Peppers:v2` and set `CurrentPepper` to `v1`; deploy everywhere.
2. `CurrentPepper` = `v2`; deploy. Every user moves at the next sign-in; sessions go on.
3. The log at start says how many users each pepper has (`Stored passwords with pepper v1: 12 users`; `none` = a hash of before the pepper). None left: remove `v1`.
4. Some never come back, or `v1` is lost: remove it and add `v1` to `RetiredPeppers`. Those users can only reset their password; a warning in the log names their user ID.

A stored password whose pepper is neither configured nor retired stops the host at start. If the database does not answer within 15 s the host starts with a warning, and such a sign-in fails with an error, never with "wrong password".

## Settings
|`Moderato:Identity:Passwords:…`|Default|Meaning|
|-|-|-|
|`Peppers:<version>`|required|Secret; the version has 1 to 16 letters or digits|
|`CurrentPepper`|the only one|Version for new hashes; required with several|
|`RetiredPeppers:0`|-|Versions that are gone on purpose|
|`Algorithm`|`Argon2id`|`Pbkdf2` (HMAC-SHA512, .NET's own) where FIPS 140 is required: choose it before the first user, an Argon2id hash is still checked with Argon2id|
|`Argon2MemoryKiB` · `Argon2Iterations`|19456 · 2|OWASP's minimum, one lane|
|`MaxConcurrentHashes`|number of processors|More sign-ins at once wait: memory stays at this × `Argon2MemoryKiB`, plus what the garbage collector has not freed yet|
|`Pbkdf2Iterations`|210000|OWASP's minimum|

- Other settings or another algorithm: hashes change at the next sign-in too, as do those of ASP.NET Core Identity's own hasher.
- Measured (.NET 11, one core, as an App Service B1 has): 75 ms per sign-in; 200 at once took 15 s and the process stayed under 170 MiB. Four cores: 242 MiB.
- An own `IPasswordHasher<IdentityModuleUser>`: register it before `AddIdentityModule`; the pepper is then not used.

## Refuse breached passwords
Off until the app chooses one or both:
```csharp
builder.AddIdentityModule(identity => identity.UseSqlServerConnectionString("Identity")
    .RefuseBreachedPasswords(breached => breached.UseCommonPasswords().UseHaveIBeenPwned()));
```
|Choice|What|
|-|-|
|`UseCommonPasswords()`|About 92,000 most used passwords inside the package, upper and lower case the same; no connection|
|`UseHaveIBeenPwned()`|`api.pwnedpasswords.com` (allow it in the firewall). Only the first 5 characters of the SHA-1 hash leave the server, nothing about the user; no log, trace or cache of the call. No answer in 3 s: the password is accepted and the log has a warning|

- Checked wherever a password is set: own change, reset, replacing a one-time password, invitation, and the app's own `UserManager` calls. The rule code is `PasswordBreached`; the sign-in pages have the text. Not checked: passwords that exist, and the first admin's in the Migrator (works once).
- Own check: `builder.Services.AddScoped<IPasswordValidator<IdentityModuleUser>, MyCheck>()` after `AddIdentityModule`.

## Rules
- ADR-0036 (stored passwords) · [Security](../../../../moderato-engineering/skills/security/SKILL.md)
