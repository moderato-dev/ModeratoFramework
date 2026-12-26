using Azure.Core;

namespace Moderato.Mail.AzureCommunication;

/// <summary>The settings of the Azure Communication Services provider, section
/// <c>Moderato:Mail:AzureCommunication</c>.</summary>
public sealed class AzureCommunicationOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:Mail:AzureCommunication";

    /// <summary>The endpoint of the Communication Services resource (<c>https://x.communication.azure.com</c>), used
    /// with a <see cref="TokenCredential"/> (managed identity). Preferred over a connection string.</summary>
    public Uri? Endpoint { get; set; }

    /// <summary>The connection string, an alternative to <see cref="Endpoint"/>; keep it in a secret store.</summary>
    public string? ConnectionString { get; set; }

    /// <summary>The credential for <see cref="Endpoint"/>; unset = the <see cref="TokenCredential"/> registered in
    /// the host.</summary>
    public TokenCredential? Credential { get; set; }
}
