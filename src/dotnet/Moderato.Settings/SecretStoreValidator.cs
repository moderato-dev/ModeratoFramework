using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.Settings;

// On start (ValidateOnStart): a secret setting without a store would only fail when an admin saves one.
internal sealed class SecretStoreValidator<TSettings>(
    SettingDefinition secret,
    IServiceProviderIsService services
) : IValidateOptions<TSettings>
    where TSettings : class, new()
{
    public ValidateOptionsResult Validate(string? name, TSettings options) =>
        services.IsService(typeof(ISecretStore))
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(
                $"'{secret.Key}' is a secret setting, but the host has no secret store. Choose one: "
                + "settings.UseDatabaseSecretStore() in AddSettingsModule, services.AddAzureKeyVaultSecretStore() "
                + "(Moderato.Settings.AzureKeyVault) or services.AddSecretStore(...) for an own adapter.");
}
