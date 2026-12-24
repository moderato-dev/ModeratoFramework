# Moderato.Modules.AuthorizationServer.KeyVault

The certificates of the authorization server ([Moderato.Modules.AuthorizationServer](Moderato.Modules.AuthorizationServer.md)) from Azure Key Vault. A package of its own: an app outside Azure carries no Azure SDK.

## Install
1. `<PackageReference Include="Moderato.Modules.AuthorizationServer.KeyVault" />` in the host, and `Azure.Identity` for the credential.
2. In Key Vault: two certificates, RSA, private key exportable (self-signed is fine). The app's identity gets the roles Key Vault Certificate User and Key Vault Secrets User.

## Use
```csharp
builder.AddAuthorizationServerModule(server => server
    .UseSqlServerConnectionString("AuthorizationServer", fallbackName: "Default")
    .UseKeyVaultCertificates(
        new Uri("https://my-app.vault.azure.net/"),
        new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned),
        signingCertificate: "oauth-signing",
        encryptionCertificate: "oauth-encryption",
        newVersionMakesTokensAfter: TimeSpan.FromDays(30)));
```
- Every enabled version that has not expired reads tokens. An instance chooses at start which one makes them: the one that expires last, of those older than `newVersionMakesTokensAfter`.

## Rotate
1. Add a version, or let Key Vault do it.
2. Restart every instance within `newVersionMakesTokensAfter`: they load the new version, the old one still makes the tokens. An instance that did not restart in time answers 401 to tokens of the new version.
3. After that time, restart again (any deploy): the new version makes the tokens.
4. Disable the old version when the longest `RefreshToken` lifetime has passed since step 3 on the last instance.

- `newVersionMakesTokensAfter` is longer than the time between two restarts of every instance (deploys, or a scheduled restart). `TimeSpan.Zero` only with one instance.
- An expired version is not loaded. Rotate at least `newVersionMakesTokensAfter`, plus the time to the next restart, plus the longest `RefreshToken` lifetime before the old one expires.

## Start
- Read at start: without access, or without a valid version, the host does not start.

## Rules
- ADR-0066
