using Microsoft.Extensions.Options;

namespace Moderato.Mail.Smtp;

internal sealed class SmtpOptionsValidator : IValidateOptions<SmtpOptions>
{
    public ValidateOptionsResult Validate(string? name, SmtpOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.Host))
            return ValidateOptionsResult.Fail($"{SmtpOptions.SectionName}:{nameof(options.Host)} is not set.");

        if (options.Port is < 0 or > 65535)
            return ValidateOptionsResult.Fail($"{SmtpOptions.SectionName}:{nameof(options.Port)} is {options.Port}.");

        return string.IsNullOrEmpty(options.UserName) != string.IsNullOrEmpty(options.Password)
            ? ValidateOptionsResult.Fail(
                $"{SmtpOptions.SectionName}: set both {nameof(options.UserName)} and "
                + $"{nameof(options.Password)}, or neither.")
            : ValidateOptionsResult.Success;
    }
}
