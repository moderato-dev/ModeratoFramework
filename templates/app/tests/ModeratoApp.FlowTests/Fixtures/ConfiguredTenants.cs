using Microsoft.Extensions.Configuration;

namespace ModeratoApp.FlowTests.Fixtures;

/// <summary>The tenant names of <c>Moderato:MultiTenancy:Tenants</c>: the one place a test gets them from.</summary>
public static class ConfiguredTenants
{
    public static string First(IConfiguration configuration) => Ids(configuration)[0];

    public static string Second(IConfiguration configuration) =>
        Ids(configuration) is [_, var second, ..] ? second : throw new InvalidOperationException("Moderato:MultiTenancy:Tenants has one tenant; a test of tenant isolation needs a second (the tenants template parameter).");

    private static List<string> Ids(IConfiguration configuration) =>
        [.. configuration.GetSection("Moderato:MultiTenancy:Tenants").GetChildren().Select(tenant => tenant["Id"]!)];
}
