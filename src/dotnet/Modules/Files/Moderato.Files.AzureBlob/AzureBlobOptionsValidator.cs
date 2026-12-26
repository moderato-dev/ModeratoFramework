using Microsoft.Extensions.Options;

namespace Moderato.Files.AzureBlob;

internal sealed class AzureBlobOptionsValidator : IValidateOptions<AzureBlobOptions>
{
    public ValidateOptionsResult Validate(string? name, AzureBlobOptions options)
    {
        var section = AzureBlobOptions.SectionName + (string.IsNullOrEmpty(name) ? "" : $":Accounts:{name}");
        if (options.ServiceUri is null == string.IsNullOrWhiteSpace(options.ConnectionStringName))
        {
            return ValidateOptionsResult.Fail(
                $"{section}: set exactly one of {nameof(options.ServiceUri)} (managed identity) or "
                + $"{nameof(options.ConnectionStringName)} (emulator, dev).");
        }

        return options.ServiceUri is { IsAbsoluteUri: false }
            ? ValidateOptionsResult.Fail(
                $"{section}:{nameof(options.ServiceUri)} is '{options.ServiceUri}'; use the full address "
                + "(https://<account>.blob.core.windows.net).")
            : ValidateOptionsResult.Success;
    }
}
