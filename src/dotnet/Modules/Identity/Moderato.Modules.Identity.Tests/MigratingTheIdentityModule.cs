using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Modules.Identity.Infrastructure.Database;
using Moderato.Modules.Identity.Migrations;
using Moderato.MultiTenancy;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingTheIdentityModule(
    TestSqlServer sqlServer
)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task On_an_empty_database_the_schema_matches_the_model(bool hasUsersPerTenant)
    {
        await using var database = await CreateAsync("empty", _ => { });

        IdentityMigrations.MigrateUp(database.ConnectionString, hasUsersPerTenant);

        await using var services = Build(database, hasUsersPerTenant);
        await SchemaAssert.MatchesModelAsync<IdentityModuleDbContext>(services);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Preview_accounts_keep_their_id_password_and_logins(bool hasUsersPerTenant)
    {
        var id = Guid.NewGuid();
        await using var database = await CreateAsync("preview", PreviewDatabase.MigrateUp);
        await PreviewDatabase.AddAccountAsync(database.ConnectionString, id.ToString(), "bob@contoso.test");

        IdentityMigrations.MigrateUp(database.ConnectionString, hasUsersPerTenant);

        await using var services = Build(database, hasUsersPerTenant);
        await SchemaAssert.MatchesModelAsync<IdentityModuleDbContext>(services);
        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var bob = (await users.FindByNameAsync("bob@contoso.test"))!;
        Assert.Equal((id, "bob@contoso.test", true), (bob.Id, bob.DisplayName, bob.IsEnabled));
        Assert.True(await users.CheckPasswordAsync(bob, PreviewDatabase.Password));
        Assert.Equal(id, (await users.FindByLoginAsync("windows", "S-1-5-21-1-2-3-1001"))!.Id);
        Assert.Equal("teller", Assert.Single(await users.GetClaimsAsync(bob)).Value);
    }

    [Fact]
    public async Task An_account_id_that_is_not_a_GUID_stops_the_migration_and_changes_nothing()
    {
        await using var database = await CreateAsync("textid", PreviewDatabase.MigrateUp);
        await PreviewDatabase.AddAccountAsync(database.ConnectionString, "bob", "bob@contoso.test");

        var exception = Assert.ThrowsAny<Exception>(
            () => IdentityMigrations.MigrateUp(database.ConnectionString, hasUsersPerTenant: false));

        Assert.Contains("is not a GUID", exception.ToString(), StringComparison.Ordinal);
        Assert.Equal(1, await RowsAsync(database, "[identity].AspNetUsers WHERE [Id] = 'bob'"));
    }

    [Fact]
    public async Task A_second_run_applies_nothing()
    {
        await using var database = await CreateAsync("second", _ => { });
        IdentityMigrations.MigrateUp(database.ConnectionString, hasUsersPerTenant: true);
        var before = await RowsAsync(database, "[identity].VersionInfo");

        IdentityMigrations.MigrateUp(database.ConnectionString, hasUsersPerTenant: true);

        Assert.Equal(before, await RowsAsync(database, "[identity].VersionInfo"));
    }

    [Fact]
    public async Task An_app_that_gets_tenants_later_adds_the_tenant_columns_then()
    {
        await using var database = await CreateAsync("later", _ => { });
        IdentityMigrations.MigrateUp(database.ConnectionString, hasUsersPerTenant: false);

        IdentityMigrations.MigrateUp(database.ConnectionString, hasUsersPerTenant: true);

        await using var services = Build(database, hasUsersPerTenant: true);
        await SchemaAssert.MatchesModelAsync<IdentityModuleDbContext>(services);
    }

    private Task<TestDatabase> CreateAsync(string name, Action<string> migrate) => sqlServer.CreateDatabaseAsync(
        $"identity_{name}",
        (connectionString, _) =>
        {
            migrate(connectionString);
            return Task.CompletedTask;
        },
        TestContext.Current.CancellationToken);

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security",
        "CA2100",
        Justification = "Test helper: every caller passes a constant.")]
    private static async Task<int> RowsAsync(TestDatabase database, string from)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand($"SELECT COUNT(*) FROM {from}", connection);
        return (int)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
    }

    private static ServiceProvider Build(TestDatabase database, bool hasUsersPerTenant)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddTestPepper();
        builder.Services.AddAuthentication();   // the host's, as AddModeratoBff adds it
        if (hasUsersPerTenant)
            builder.Services.AddModeratoMultiTenancy();
        builder.AddIdentityModule(identity =>
        {
            identity.UseSqlServer(database.ConnectionString);
            if (hasUsersPerTenant)
                identity.UseUsersPerTenant();
        });
        return builder.Services.BuildServiceProvider();
    }
}
