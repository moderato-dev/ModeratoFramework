using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Moderato.Testing.Architecture;
using Ticketing.Host;

namespace Ticketing.ConventionTests;

/// <summary>
/// The host registers its own modules (AppModules.cs, ADR-0044): every subscription and job they declare has a host
/// that runs it. Built only, with the default adapters; nothing connects.
/// </summary>
public sealed class RunningEveryBackgroundWork
{
    private const string Unused = "Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true";

    /// <summary>
    /// With the default in-process adapters this proves the wiring only (the host receives and processes its own work),
    /// not cross-process coverage: that needs out-of-process adapters and a second host.
    /// </summary>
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
