using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Moderato.ServiceDefaults;

/// <summary>
/// Validates <see cref="ModeratoServiceDefaultsOptions"/>: data annotations of every nested section, explicit CORS
/// origins.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by the framework (UseMiddleware or dependency injection).")]
internal sealed class ModeratoServiceDefaultsOptionsValidator : IValidateOptions<ModeratoServiceDefaultsOptions>
{
    public ValidateOptionsResult Validate(string? name, ModeratoServiceDefaultsOptions options) => Check(options);

    internal static ValidateOptionsResult Check(ModeratoServiceDefaultsOptions options)
    {
        var failures = new List<string>();
        foreach (var section in new object[] {
            options.Limits,
            options.SecurityHeaders,
            options.RateLimiting,
            options.LogBuffering
        })
        {
            var results = new List<ValidationResult>();
            if (!Validator.TryValidateObject(
                section,
                new ValidationContext(section),
                results,
                validateAllProperties: true))
                failures.AddRange(results.Select(result => $"{section.GetType().Name}: {result.ErrorMessage}"));
        }

        foreach (var origin in options.Cors.AllowedOrigins)
        {
            if (origin.Contains('*', StringComparison.Ordinal))
                failures.Add("Cors.AllowedOrigins must list explicit origins; wildcards are not allowed.");
            else if (!Uri.TryCreate(
                origin,
                UriKind.Absolute,
                out var uri) || uri.PathAndQuery != "/" || uri.Scheme is not ("https" or "http"))
                failures.Add($"Cors.AllowedOrigins entry '{origin}' must be an origin like https://app.example.com.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
