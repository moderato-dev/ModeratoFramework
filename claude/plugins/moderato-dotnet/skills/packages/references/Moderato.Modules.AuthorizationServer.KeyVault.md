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
        encryptionCertificate: "oauth-encryption"));
```
- Every enabled version that has not expired is active. Rotate: add a version (Key Vault can do it by itself), restart every instance, disable the old version later.
- Read at start: without access, or without a valid version, the host does not start.

## Rules
- ADR-0066
