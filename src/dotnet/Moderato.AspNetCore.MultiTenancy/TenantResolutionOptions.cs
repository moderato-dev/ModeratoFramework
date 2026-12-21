using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Tenant resolution settings; validated on start.</summary>
public sealed class TenantResolutionOptions
{
    /// <summary>The claim the default resolver reads. Default <c>tenant_id</c>.</summary>
    public string ClaimType { get; set; } = "tenant_id";

    /// <summary>
    /// Status for a tenant that is not a valid ID or not in the catalog: 403 (default; the tenant comes from the user's
    /// own token) or 404 (the client chooses it in URL, header or host: do not reveal which tenants exist).
    /// </summary>
    public int UnknownTenantStatusCode { get; set; } = StatusCodes.Status403Forbidden;
}

/// <summary>Validates <see cref="TenantResolutionOptions"/>.</summary>
internal sealed class TenantResolutionOptionsValidator : IValidateOptions<TenantResolutionOptions>
{
    public ValidateOptionsResult Validate(string? name, TenantResolutionOptions options)
    {
        var failures = new List<string>();
        if (string.IsNullOrWhiteSpace(options.ClaimType))
            failures.Add($"{nameof(TenantResolutionOptions)}.{nameof(TenantResolutionOptions.ClaimType)} is required.");
        if (options.UnknownTenantStatusCode is not (StatusCodes.Status403Forbidden or StatusCodes.Status404NotFound))
            failures.Add(
                $"{nameof(TenantResolutionOptions)}.{nameof(TenantResolutionOptions.UnknownTenantStatusCode)} must be "
                + "403 or 404.");
        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
