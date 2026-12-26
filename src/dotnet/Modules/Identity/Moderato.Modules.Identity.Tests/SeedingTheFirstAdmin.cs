using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.Migrations;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.MultiTenancy;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class SeedingTheFirstAdmin(
    TestSqlServer sqlServer
)
{
    private const string Email = "first.admin@contoso.test";
    private const string Password = "One-time-secret-1";
    private const string Role = "admin";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Without_an_admin_the_Migrator_adds_one_who_must_choose_an_own_password(bool hasUsersPerTenant)
    {
        await using var database = await CreateAsync("added");

        await MigrateAsync(database, hasUsersPerTenant: hasUsersPerTenant);

        await using var services = Build(database, hasUsersPerTenant);
        await using var scope = services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var admin = (await users.FindByNameAsync(Email))!;
        Assert.Equal((Email, true, true), (admin.Email, admin.IsEnabled, admin.HasOneTimePassword));
        var hash = admin.PasswordHash!;
        Assert.Contains("keyid=v1$", hash, StringComparison.Ordinal);
        Assert.True(await users.CheckPasswordAsync(admin, Password));
        Assert.Equal(hash, admin.PasswordHash);
        var claim = Assert.Single(await users.GetClaimsAsync(admin));
        Assert.Equal((ClaimTypes.Role, Role), (claim.Type, claim.Value));
    }

    [Fact]
    public async Task A_next_run_changes_nothing_not_even_with_another_address_and_password()
    {
        await using var database = await CreateAsync("again");
        await MigrateAsync(database);
        var before = await AccountsAsync(database);

        await MigrateAsync(database, "other@contoso.test", "Another-secret-2");
        await MigrateAsync(database, email: null, password: null);

        Assert.Equal(before, await AccountsAsync(database));
    }

    [Fact]
    public async Task Two_runs_at_the_same_moment_add_one_admin()
    {
        await using var database = await CreateAsync("twice");
        await MigrateAsync(database, email: null, password: null);

        await Task.WhenAll(
            MigrateAsync(database),
            MigrateAsync(database, "other@contoso.test", "Another-secret-2"));

        Assert.Single(await AccountsAsync(database));
    }

    [Fact]
    public async Task An_account_without_the_role_that_has_the_address_is_not_changed_and_stops_the_run()
    {
        await using var database = await CreateAsync("taken");
        await MigrateAsync(database, email: null, password: null);
        await using (var services = Build(database, hasUsersPerTenant: false))
        {
            await using var scope = services.CreateAsyncScope();
            var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
            Assert.True((await users.CreateAsync(new IdentityModuleUser(Email), "Own-password-3")).Succeeded);
        }

        var before = await AccountsAsync(database);

        var exception = await Assert.ThrowsAsync<SqlException>(() => MigrateAsync(database));

        Assert.Contains("without the admin role", exception.Message, StringComparison.Ordinal);
        Assert.Equal(before, await AccountsAsync(database));
    }

    [Theory]
    [InlineData(Email, null, "needs both")]
    [InlineData(null, Password, "needs both")]
    [InlineData(Email, "Short-1", "at least 12 characters")]
    public async Task Incomplete_settings_stop_the_run(string? email, string? password, string expected)
    {
        await using var database = await CreateAsync("incomplete");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => MigrateAsync(database, email, password));

        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
        Assert.Empty(await AccountsAsync(database));
    }

    [Fact]
    public async Task Without_the_pepper_the_run_stops_and_adds_nobody()
    {
        await using var database = await CreateAsync("pepper");

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => MigrateAsync(database, passwords: []));

        Assert.Contains("Moderato:Identity:Passwords:Peppers:v1", exception.Message, StringComparison.Ordinal);
        Assert.Empty(await AccountsAsync(database));
    }

    [Fact]
    public async Task The_log_holds_neither_the_password_nor_the_address()
    {
        await using var database = await CreateAsync("log");
        using var logs = new Logs();

        await MigrateAsync(database, logs: logs);

        Assert.Contains(logs.Messages, message => message.Contains("first admin is added", StringComparison.Ordinal));
        Assert.DoesNotContain(
            logs.Messages,
            message => message.Contains(Password, StringComparison.Ordinal)
                || message.Contains(Email, StringComparison.OrdinalIgnoreCase));
    }

    private static async Task MigrateAsync(
        TestDatabase database,
        string? email = Email,
        string? password = Password,
        bool hasUsersPerTenant = false,
        Logs? logs = null,
        Dictionary<string, string?>? passwords = null)
    {
        using var loggerFactory = LoggerFactory.Create(logging =>
        {
            if (logs is not null)
                logging.AddProvider(logs).SetMinimumLevel(LogLevel.Trace);
        });
        await ModeratoMigrator.MigrateAsync(
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = database.ConnectionString,
                ["Moderato:Identity:FirstAdmin:Email"] = email,
                ["Moderato:Identity:FirstAdmin:Password"] = password,
            }).AddInMemoryCollection(passwords ?? TestPepper.Settings).Build(),
            migrator => migrator.AddIdentity(hasUsersPerTenant).AddFirstAdmin(Role, hasUsersPerTenant),
            TestContext.Current.CancellationToken,
            loggerFactory: loggerFactory);
    }

    private static async Task<List<(string Name, string Hash, string Stamp)>> AccountsAsync(TestDatabase database)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(
            "SELECT [UserName], [PasswordHash], [SecurityStamp] FROM [identity].[AspNetUsers] ORDER BY [UserName]",
            connection);
        await using var reader = await command.ExecuteReaderAsync(TestContext.Current.CancellationToken);
        var accounts = new List<(string, string, string)>();
        while (await reader.ReadAsync(TestContext.Current.CancellationToken))
            accounts.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));

        return accounts;
    }

    private Task<TestDatabase> CreateAsync(string name) => sqlServer.CreateDatabaseAsync(
        $"identity_first_admin_{name}",
        (_, _) => Task.CompletedTask,
        TestContext.Current.CancellationToken);

    private static ServiceProvider Build(TestDatabase database, bool hasUsersPerTenant)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddTestPepper();
        builder.Services.AddAuthentication();   // the host's, as AddModeratoBff adds it
        builder.AddMessagingWithoutRelay();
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
