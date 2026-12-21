using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Moderato.Testing.Architecture;
using Ticketing.Host;

namespace Ticketing.ConventionTests;

public sealed class RunningEveryBackgroundWork
{
    private const string Unused = "Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true";

    [Fact]
    public void Every_subscription_and_job_has_a_host()
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateEmptyApplicationBuilder(
            new HostApplicationBuilderSettings { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [
                ConfigurationPath.Combine(
                    HostSettings.ConnectionStringsSection,
                    HostSettings.DefaultConnectionStringName)] = Unused,
            [
                ConfigurationPath.Combine(
                    HostSettings.ConnectionStringsSection,
                    HostSettings.AuditConnectionStringName)] = Unused,
        });
        builder.AddAppModules();
        using var host = builder.Build();

        HostConventions.EverySubscriptionAndJobHasAHost(host.Services);
    }
}
