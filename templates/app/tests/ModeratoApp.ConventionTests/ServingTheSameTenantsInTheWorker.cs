using System.Text.Json;

namespace ModeratoApp.ConventionTests;

public sealed class ServingTheSameTenantsInTheWorker
{
    [Fact]
    public void The_worker_serves_the_tenants_of_the_host()
    {
        var src = Path.Combine(AppRootLocation.AppRoot(), "src");

        Assert.Equal(
            Tenants(Path.Combine(src, "ModeratoApp.Host", "appsettings.json")),
            Tenants(Path.Combine(src, "ModeratoApp.Worker", "appsettings.json")));
    }

    private static string[] Tenants(string appsettings)
    {
        using var settings = JsonDocument.Parse(File.ReadAllText(appsettings));
        return [
            .. settings.RootElement.GetProperty("Moderato").GetProperty(
                "MultiTenancy").GetProperty("Tenants").EnumerateArray().Select(
                tenant => $"{tenant.GetProperty("Id")} {tenant.GetProperty("Slug")}")
        ];
    }
}
