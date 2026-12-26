using Microsoft.Extensions.Options;

namespace Moderato.Mail.AzureCommunication;

internal sealed class AzureCommunicationOptionsValidator : IValidateOptions<AzureCommunicationOptions>
{
    public ValidateOptionsResult Validate(string? name, AzureCommunicationOptions options)
    {
        const string section = AzureCommunicationOptions.SectionName;
        var hasEndpoint = options.Endpoint is not null;
        var hasConnectionString = !string.IsNullOrWhiteSpace(options.ConnectionString);
        if (hasEndpoint == hasConnectionString)
        {
            return ValidateOptionsResult.Fail(
                $"{section}: set {nameof(options.Endpoint)} (managed identity) or "
                + $"{nameof(options.ConnectionString)}, not both.");
        }

        return options.Endpoint is { IsAbsoluteUri: false }
            ? ValidateOptionsResult.Fail($"{section}:{nameof(options.Endpoint)} is not an absolute URL.")
            : ValidateOptionsResult.Success;
    }
}
