using Moderato.Testing.Integration;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// The host as built for its endpoints and OpenAPI document: placeholder connection strings (nothing connects), no relay,
/// no job worker.
/// </summary>
public sealed class AppHost : ModeratoWebApplicationFactory<Program>
{
    private const string Unused = "Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true";

    public AppHost() =>
        this.WithConnectionString("Default", Unused)
            .WithConnectionString("Audit", Unused)
            .WithSetting("Moderato:Messaging:Relay:IsEnabled", "false")
            .WithSetting("Host:IsJobsWorkerEnabled", "false");
}
