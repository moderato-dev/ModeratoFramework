using Microsoft.Extensions.Configuration;
using Moderato.Messaging;
using Moderato.Testing.Integration;
using ModeratoApp.Host;

namespace ModeratoApp.ConventionTests;

public sealed class AppHost : ModeratoWebApplicationFactory<Program>
{
    private const string Unused = "Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true";

    public AppHost() =>
        this.WithConnectionString(HostSettings.DefaultConnectionStringName, Unused)
            .WithConnectionString(HostSettings.AuditConnectionStringName, Unused)
            .WithSetting(
                ConfigurationPath.Combine(OutboxRelayOptions.SectionName, nameof(OutboxRelayOptions.IsEnabled)),
                "false")
            .WithSetting(
                ConfigurationPath.Combine(WebHostOptions.Section, nameof(WebHostOptions.IsJobsWorkerEnabled)),
                "false");
}
