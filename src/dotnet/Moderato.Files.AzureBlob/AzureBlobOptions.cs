using Azure.Core;

namespace Moderato.Files.AzureBlob;

/// <summary>Settings of the Azure Blob adapter, section <see cref="SectionName"/>. Connect with exactly one of
/// <see cref="ServiceUri"/> + a <see cref="TokenCredential"/> (managed identity) or
/// <see cref="ConnectionStringName"/> (emulator, dev).</summary>
public sealed class AzureBlobOptions
{
    /// <summary>The configuration section; a named account is under <c>Accounts:&lt;name&gt;</c>.</summary>
    public const string SectionName = "Moderato:Files:AzureBlob";

    /// <summary>The storage account (<c>https://stshopprd.blob.core.windows.net</c>), reached with
    /// <see cref="Credential"/> or the host's <see cref="TokenCredential"/>.</summary>
    public Uri? ServiceUri { get; set; }

    /// <summary>The name of the connection string (<c>ConnectionStrings:&lt;name&gt;</c>): emulator and dev only.
    /// </summary>
    public string? ConnectionStringName { get; set; }

    /// <summary>The credential for <see cref="ServiceUri"/>; unset = the <see cref="TokenCredential"/> registered in
    /// the host. Code only.</summary>
    public TokenCredential? Credential { get; set; }
}
