using Banking.Domain.Shared;
using Banking.Host;
using Microsoft.Extensions.Configuration;
using Moderato.Messaging;
using Moderato.Testing.Integration;

namespace Banking.ConventionTests;

public sealed class BankingHost : ModeratoWebApplicationFactory<Program>
{
    private const string Unused = "Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true";

    public BankingHost() =>
        this.WithConnectionString(BankingNames.ConnectionStringName, Unused)
            .WithConnectionString(HostSettings.AuditConnectionStringName, Unused)
            .WithSetting(
                ConfigurationPath.Combine(OutboxRelayOptions.SectionName, nameof(OutboxRelayOptions.IsEnabled)),
                "false")
            .WithSetting(
                ConfigurationPath.Combine(WebHostOptions.Section, nameof(WebHostOptions.IsJobsWorkerEnabled)),
                "false");
}
