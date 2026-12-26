using Microsoft.Extensions.Options;

namespace Moderato.Files.S3;

internal sealed class S3OptionsValidator : IValidateOptions<S3Options>
{
    public ValidateOptionsResult Validate(string? name, S3Options options)
    {
        var section = S3Options.SectionName + (string.IsNullOrEmpty(name) ? "" : $":Accounts:{name}");
        if (string.IsNullOrWhiteSpace(options.Region) && options.ServiceUrl is null)
        {
            return ValidateOptionsResult.Fail(
                $"{section}: set {nameof(options.Region)} (AWS) or {nameof(options.ServiceUrl)} (another S3 storage).");
        }

        return options.ServiceUrl is { IsAbsoluteUri: false }
            ? ValidateOptionsResult.Fail(
                $"{section}:{nameof(options.ServiceUrl)} is '{options.ServiceUrl}'; use the full address "
                + "(https://storage.example.com).")
            : ValidateOptionsResult.Success;
    }
}
