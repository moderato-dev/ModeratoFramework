using FluentMigrator.Runner;
using FluentMigrator.Runner.VersionTableInfo;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Migrations;
using Moderato.Modules.Identity.Migrations;

namespace Moderato.Modules.Identity.Tests;

/// <summary>An identity database as the previews before 0.1.0-preview.6 left it: version 1, local accounts with text
/// ids.</summary>
internal static class PreviewDatabase
{
    public const string Password = "Correct-horse-1";
    private const long PreviewVersion = 2026_12_17_0001;

    public static void MigrateUp(string connectionString)
    {
        using var services = new ServiceCollection()
            .AddFluentMigratorCore()
            .ConfigureRunner(runner => runner
                .AddSqlServer()
                .WithGlobalConnectionString(connectionString)
                .ScanIn(typeof(IdentityMigrations).Assembly).For.Migrations())
            .AddScoped<IVersionTableMetaData>(_ => new ModuleVersionTable(IdentityMigrations.Schema))
            .BuildServiceProvider();
        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<IMigrationRunner>().MigrateUp(PreviewVersion);
    }

    public static async Task AddAccountAsync(string connectionString, string id, string userName)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        await using var command = new SqlCommand(
            """
            INSERT INTO [identity].[AspNetUsers] ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail],
                [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumberConfirmed],
                [TwoFactorEnabled], [LockoutEnabled], [AccessFailedCount])
            VALUES (@id, @name, UPPER(@name), @name, UPPER(@name), 1, @hash, 'stamp', 'stamp', 0, 0, 1, 0);
            INSERT INTO [identity].[AspNetUserLogins] VALUES ('windows', 'S-1-5-21-1-2-3-1001', 'Windows', @id);
            INSERT INTO [identity].[AspNetUserClaims] ([UserId], [ClaimType], [ClaimValue]) VALUES (@id, 'role', 'teller');
            INSERT INTO [identity].[AspNetUserTokens] VALUES (@id, 'provider', 'name', 'value');
            """,
            connection);
        command.Parameters.AddWithValue("@id", id);
        command.Parameters.AddWithValue("@name", userName);
        command.Parameters.AddWithValue(
            "@hash",
            new PasswordHasher<IdentityUser>().HashPassword(new IdentityUser(userName), Password));
        await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
    }
}
