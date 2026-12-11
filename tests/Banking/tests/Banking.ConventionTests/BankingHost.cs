using Moderato.Testing.Integration;

namespace Banking.ConventionTests;

/// <summary>
/// The host as built for its endpoints and OpenAPI document: placeholder connection strings (nothing connects), no relay,
/// no job worker.
/// </summary>
public sealed class BankingHost : ModeratoWebApplicationFactory<Program>
{
    private const string Unused = "Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true";

    public BankingHost() =>
        this.WithConnectionString("Banking", Unused)
            .WithConnectionString("Audit", Unused)
            .WithSetting("Moderato:Messaging:Relay:IsEnabled", "false")
            .WithSetting("Host:IsJobsWorkerEnabled", "false");
}
