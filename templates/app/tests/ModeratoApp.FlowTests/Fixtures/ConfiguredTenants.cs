using Microsoft.Extensions.Configuration;
using Moderato.MultiTenancy;

namespace ModeratoApp.FlowTests.Fixtures;

/// <summary>The tenant names of <c>Moderato:MultiTenancy:Tenants</c>: the one place a test gets them from.</summary>
public static class ConfiguredTenants
{
    public static string First(IConfiguration configuration) => Ids(configuration)[0];

    public static string Second(IConfiguration configuration) =>
        Ids(configuration) is [_, var second, ..]
            ? second
            : throw new InvalidOperationException(
                $"{Key()} has one tenant; a test of tenant isolation needs a second (the tenants template parameter).");

    /// <summary>The key of the tenants, or of a tenant's setting: <c>Key(0, nameof(TenantOptions.Id))</c>.</summary>
    public static string Key(params object[] tenantPath) =>
        ConfigurationPath.Combine(
            [
                MultiTenancyOptions.SectionName,
                nameof(MultiTenancyOptions.Tenants),
                .. tenantPath.Select(segment => $"{segment}")
            ]);

    private static List<string> Ids(IConfiguration configuration) =>
        [
            .. configuration.GetSection(MultiTenancyOptions.SectionName).Get<MultiTenancyOptions>()?.Tenants.Select(
                tenant => tenant.Id) ?? []
        ];
}
