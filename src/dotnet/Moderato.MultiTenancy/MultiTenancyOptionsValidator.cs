using System.ComponentModel.DataAnnotations;
using Microsoft.Extensions.Options;

namespace Moderato.MultiTenancy;

/// <summary>
/// Data annotations of the options and of each tenant, plus unique IDs. Written here because
/// Microsoft.Extensions.Options.DataAnnotations is not part of the base framework.
/// </summary>
internal sealed class MultiTenancyOptionsValidator : IValidateOptions<MultiTenancyOptions>
{
    public ValidateOptionsResult Validate(string? name, MultiTenancyOptions options)
    {
        var failures = new List<string>();
        Collect(options, string.Empty, failures);
        for (var i = 0; i < options.Tenants.Count; i++)
        {
            Collect(options.Tenants[i], $"Tenants[{i}].", failures);
        }

        failures.AddRange(options.Tenants
            .GroupBy(tenant => tenant.Id, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => $"Tenant ID '{group.Key}' is configured more than once."));

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static void Collect(object instance, string prefix, List<string> failures)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(instance, new ValidationContext(instance), results, validateAllProperties: true);
        failures.AddRange(results.Select(result =>
            $"{MultiTenancyOptions.SectionName}: {prefix}{string.Join(",", result.MemberNames)}: "
            + $"{result.ErrorMessage}"));
    }
}
