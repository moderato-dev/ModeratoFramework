using Microsoft.Extensions.Configuration;
using Moderato.MultiTenancy;

namespace ModeratoApp.FlowTests.Fixtures;

public static class ConfiguredTenants
{
    public static string First(IConfiguration configuration) => Ids(configuration)[0];

    public static string Second(IConfiguration configuration) =>
        Ids(configuration) is [_, var second, ..]
            ? second
            : throw new InvalidOperationException(
                $"{Key()} has one tenant; a test of tenant isolation needs a second (the tenants template parameter).");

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
