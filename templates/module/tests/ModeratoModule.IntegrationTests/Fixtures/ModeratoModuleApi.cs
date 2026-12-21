//#if (hasIntegration)
using Microsoft.Extensions.Configuration;
using Moderato.Http;
//#endif
using Moderato.Testing.Integration;
using ModeratoModule.Database.Migrations;
using ModeratoModule.Domain.Shared;
//#if (hasIntegration)
using ModeratoModule.Infrastructure.ModeratoIntegration;
//#endif
using ModeratoModule.Module;

namespace ModeratoModule.IntegrationTests.Fixtures;

/// <summary>
/// The module alone (no app host) on its own migrated database (one per test class), in environment <c>Testing</c> (the
/// production rules: no exception details, idempotency stores required), with the relay and the job worker off (tests
/// run them).
/// </summary>
public sealed class ModeratoModuleApi(
    TestSqlServer sqlServer
) : ModuleFixture<ModeratoModuleModule>(sqlServer)
{
    /// <summary>
    /// The tenant the tests act in: the only tenant of this module host, set in <see cref="ConfigureHost"/>; it need
    /// not be a tenant of the app.
    /// </summary>
    public const string Tenant = "test-tenant";

    protected override string ConnectionStringName => ModeratoModuleNames.ConnectionStringName;

    /// <summary>The module's own migrations (its schema, its history table), nothing of other modules.</summary>
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        ModeratoModuleMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }

    protected override void ConfigureHost(ModuleHostBuilder builder) => builder
//#if (hasIntegration)
        // The outbound client needs an address (the test host refuses real calls: stub the handler per test).
        .WithSetting(
            ConfigurationPath.Combine(
                ModeratoHttpClientOptions.SectionName,
                ModeratoIntegrationClient.ClientName,
                nameof(ModeratoHttpClientOptions.BaseAddress)),
            "https://integration.example.com/v1/")
//#endif
        .WithTenants(Tenant);

    /// <summary>
    /// A client of <paramref name="tenant"/> with <paramref name="permissions"/>, as user <paramref name="userId"/>.
    /// </summary>
    public HttpClient Client(string tenant, string userId, params string[] permissions) =>
        CreateClientAs(user => user.WithId(userId).InTenant(tenant).WithPermissions(permissions));
}
