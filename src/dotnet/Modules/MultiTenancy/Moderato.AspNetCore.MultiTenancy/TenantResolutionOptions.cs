using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.MultiTenancy;

/// <summary>Tenant resolution settings; validated on start.</summary>
public sealed class TenantResolutionOptions
{
    /// <summary>The claim with the tenant IDs the user belongs to, whatever names the tenant. Default
    /// <c>tenant_id</c>.</summary>
    public string ClaimType { get; set; } = "tenant_id";

    /// <summary>Names that are never a tenant: a subdomain (<c>www</c>), and the first path segment with the format
    /// <c>/{tenant}</c>.</summary>
    public ISet<string> ReservedNames { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        ".well-known", "account", "api", "assets", "bff", "connect", "health", "mcp", "openapi", "scalar",
        "sign-in-refused", "www",
    };

    /// <summary>The format of <see cref="TenantResolutionBuilder.UsePath"/>; <see langword="null"/> without
    /// it.</summary>
    public string? PathFormat { get; internal set; }

    /// <summary>The session of the browser decides the tenant of a request that names none itself: set by
    /// <see cref="TenantResolutionBuilder.UseClaim"/> and <c>UseSessionChoice()</c>.</summary>
    public bool IsTenantInSession { get; set; }

    internal IList<string> BaseDomains { get; } = [];
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class TenantResolutionOptionsValidator(
    IServiceProviderIsService services
) : IValidateOptions<TenantResolutionOptions>
{
    public ValidateOptionsResult Validate(string? name, TenantResolutionOptions options)
    {
        if (!services.IsService(typeof(ITenantResolver)))
        {
            return ValidateOptionsResult.Fail(
                "This app has tenants but does not say how a request names its tenant. Choose one or more in "
                + "AddModeratoMultiTenancy(tenants => tenants...): UsePath(\"/t/{tenant}\"), "
                + "UseSubdomain(\"app.com\"), UseHeader(), UseClaim(), UseSessionChoice() (cookie BFF) or "
                + "UseResolver<T>().");
        }

        return string.IsNullOrWhiteSpace(options.ClaimType)
            ? ValidateOptionsResult.Fail(
                $"{nameof(TenantResolutionOptions)}.{nameof(TenantResolutionOptions.ClaimType)} is required.")
            : ValidateOptionsResult.Success;
    }
}
