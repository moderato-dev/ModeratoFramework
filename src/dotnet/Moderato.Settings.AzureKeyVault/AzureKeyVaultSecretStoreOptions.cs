using System.ComponentModel.DataAnnotations;
using Azure.Core;
using Microsoft.Extensions.Options;

namespace Moderato.Settings.AzureKeyVault;

/// <summary>The vault of the secret settings, section <see cref="SectionName"/>; validated on start.</summary>
public sealed class AzureKeyVaultSecretStoreOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:Settings:AzureKeyVault";

    /// <summary>The vault: <c>https://kv-shop-prd-weu-001.vault.azure.net/</c>.</summary>
    [Required]
    public Uri? VaultUri { get; set; }

    /// <summary>Start of every secret name. Two apps or environments that share a vault need different ones.</summary>
    [Required]
    [RegularExpression("^[a-zA-Z][a-zA-Z0-9-]{0,59}$")]
    public string NamePrefix { get; set; } = "setting";

    /// <summary>The credential; unset = the <see cref="TokenCredential"/> registered in the host. Code only.</summary>
    public TokenCredential? Credential { get; set; }
}

[OptionsValidator]
internal sealed partial class AzureKeyVaultSecretStoreOptionsValidator
    : IValidateOptions<AzureKeyVaultSecretStoreOptions>;
