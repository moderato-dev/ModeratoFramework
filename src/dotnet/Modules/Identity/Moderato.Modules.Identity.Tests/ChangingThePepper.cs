using Moderato.Modules.Identity.Infrastructure.Database;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.ServiceDefaults;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingThePepper(
    TestSqlServer sqlServer
)
{
    private const string Second = "another-secret-of-this-environment-2";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_password_of_before_the_pepper_is_stored_the_new_way_at_the_next_sign_in_and_sessions_go_on()
    {
        await using var database = await CreateAsync("native");
        await using var app = await AccountApp.StartAsync(database.ConnectionString);
        await app.AddLocalAccountAsync("old@contoso.test");
        using var open = await app.SignInAsync("old@contoso.test");
        await StoreAsync(database, new PasswordHasher<IdentityModuleUser>().HashPassword(new(), AccountApp.Password));

        using var next = await app.SignInAsync("old@contoso.test");
        app.Time.Advance(TimeSpan.FromMinutes(20));
        using var still = await open.FetchAsync("/api/moderato/identity/account");

        Assert.Contains("keyid=v1$", await StoredAsync(app), StringComparison.Ordinal);
        await still.AssertStatusAsync(HttpStatusCode.OK);
    }

    [Fact]
    public async Task A_new_pepper_takes_over_at_the_next_sign_in_while_the_old_one_is_configured()
    {
        await using var database = await CreateAsync("rotated");
        await using (var before = await AccountApp.StartAsync(database.ConnectionString))
            await before.AddLocalAccountAsync("ada@contoso.test");

        await using var app = await AccountApp.StartAsync(
            database.ConnectionString,
            TestPepper.Of("v2", ("v1", TestPepper.Secret), ("v2", Second)));
        using var signedIn = await app.SignInAsync("ada@contoso.test");

        Assert.Contains("keyid=v2$", await StoredAsync(app), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_host_without_the_pepper_of_stored_passwords_does_not_start_until_the_app_retires_it()
    {
        await using var database = await CreateAsync("gone");
        await using (var before = await AccountApp.StartAsync(database.ConnectionString))
            await before.AddLocalAccountAsync("ada@contoso.test");
        var settings = TestPepper.Of("v2", ("v2", Second));

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => AccountApp.StartAsync(database.ConnectionString, settings));
        await using var app = await AccountApp.StartAsync(
            database.ConnectionString,
            settings.With("RetiredPeppers:0", "v1"));

        Assert.Contains("'v1'", exception.Message, StringComparison.Ordinal);
        Assert.Contains("Users: 1", exception.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_host_set_up_as_the_template_starts_with_only_the_new_pepper(bool isFirstLost)
    {
        await using var database = await CreateAsync(isFirstLost ? "template_retired" : "template_removed");
        if (isFirstLost)
        {
            await using var before = await AccountApp.StartAsync(database.ConnectionString);
            await before.AddLocalAccountAsync("ada@contoso.test");
        }

        var settings = TestPepper.Of("v2", ("v2", Second));
        await using var app = await AccountApp.StartAsync(
            database.ConnectionString,
            isFirstLost ? settings.With("RetiredPeppers:0", "v1") : settings,
            host: AddPepperAsTheTemplate);
        await app.AddLocalAccountAsync("grace@contoso.test");
        using var signedIn = await app.SignInAsync("grace@contoso.test");
    }

    [Theory]
    [InlineData("v2", "v1", "a-secret-that-is-long-enough-for-this", "'v2'")]
    [InlineData("v1", "v1", "too-short-secret", "at least 32")]
    [InlineData("v1", "v1", "@Microsoft.KeyVault(SecretUri=https://kv.test/secrets/x)", "was not resolved")]
    [InlineData("v-1", "v-1", "a-secret-that-is-long-enough-for-this", "not valid")]
    public async Task A_host_without_a_usable_pepper_does_not_start_and_never_shows_the_secret(
        string? current,
        string version,
        string secret,
        string expected)
    {
        var exception = await Assert.ThrowsAsync<OptionsValidationException>(
            () => AccountApp.StartAsync("Server=none", TestPepper.Of(current, (version, secret))));

        Assert.Contains(expected, exception.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_host_with_local_accounts_needs_a_pepper_and_with_several_the_current_one()
    {
        var none = await Assert.ThrowsAsync<OptionsValidationException>(
            () => AccountApp.StartAsync("Server=none", []));
        var several = await Assert.ThrowsAsync<OptionsValidationException>(
            () => AccountApp.StartAsync("Server=none", TestPepper.Of(null, ("v1", TestPepper.Secret), ("v2", Second))));

        Assert.Contains("Moderato:Identity:Passwords:Peppers:v1", none.Message, StringComparison.Ordinal);
        Assert.Contains("CurrentPepper", several.Message, StringComparison.Ordinal);
    }

    // The lines of templates/app/src/ModeratoApp.Host/Setup/SignIn.cs; scripts/tests/templates.test.mjs guards them there.
    private static void AddPepperAsTheTemplate(WebApplicationBuilder builder)
    {
        if (builder.Environment.IsDevelopment())
            builder.AddModeratoSharedSecret(IdentityModuleBuilder.PasswordPepperKey);
    }

    private static async Task<string> StoredAsync(AccountApp app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Users.SingleAsync(Cancel))
            .PasswordHash!;
    }

    private static async Task StoreAsync(TestDatabase database, string hash)
    {
        await using var connection = new SqlConnection(database.ConnectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new SqlCommand(
            "UPDATE [identity].[AspNetUsers] SET [PasswordHash] = @hash",
            connection);
        command.Parameters.AddWithValue("@hash", hash);
        await command.ExecuteNonQueryAsync(Cancel);
    }

    private Task<TestDatabase> CreateAsync(string name) => sqlServer.CreateDatabaseAsync(
        $"identity_pepper_{name}",
        (connectionString, _) =>
        {
            Migrations.IdentityMigrations.MigrateUp(connectionString, hasUsersPerTenant: false);
            Files.Migrations.FilesMigrations.MigrateUp(connectionString);
            return Task.CompletedTask;
        },
        Cancel);
}
