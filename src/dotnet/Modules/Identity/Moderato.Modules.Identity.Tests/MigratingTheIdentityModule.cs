using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.Identity.Migrations;
using Moderato.Testing.Integration;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingTheIdentityModule(
    IdentityDatabase database
) : IClassFixture<IdentityDatabase>
{
    [Fact]
    public async Task The_migrated_schema_matches_the_Identity_model()
    {
        await using var services = Build();

        await SchemaAssert.MatchesModelAsync<IdentityModuleDbContext>(services);
    }

    [Fact]
    public async Task An_account_with_a_password_and_a_login_is_stored_and_found()
    {
        await using var services = Build();
        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = new IdentityUser("bob@contoso.test");

        Assert.True((await users.CreateAsync(user, "Correct-horse-1")).Succeeded);
        Assert.True(
            (await users.AddLoginAsync(
                user,
                new UserLoginInfo("windows", "S-1-5-21-1-2-3-1001", "Windows"))).Succeeded);

        Assert.True(
            await users.CheckPasswordAsync((await users.FindByNameAsync("bob@contoso.test"))!, "Correct-horse-1"));
        Assert.Equal(user.Id, (await users.FindByLoginAsync("windows", "S-1-5-21-1-2-3-1001"))!.Id);
    }

    [Fact]
    public async Task A_second_run_applies_nothing()
    {
        var before = await VersionInfoRowsAsync();

        var exception = Record.Exception(() => IdentityMigrations.MigrateUp(database.Database.ConnectionString));

        Assert.Null(exception);
        Assert.Equal(before, await VersionInfoRowsAsync());
    }

    private async Task<int> VersionInfoRowsAsync()
    {
        await using var services = Build();
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>();
        return await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [identity].VersionInfo").SingleAsync();
    }

    private ServiceProvider Build()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddAuthentication();   // the host's, as AddModeratoBff adds it
        builder.AddIdentityModule(identity => identity.UseSqlServer(database.Database.ConnectionString));
        return builder.Services.BuildServiceProvider();
    }
}

// A collection fixture, not an assembly fixture: the fast tests run without SQL Server.
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

public sealed class IdentityDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        IdentityMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }
}
