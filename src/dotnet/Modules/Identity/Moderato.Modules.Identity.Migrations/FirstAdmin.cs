using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.Migrations;

internal static partial class FirstAdmin
{
    public const string Section = "Moderato:Identity:FirstAdmin";

    private const string EmailKey = $"{Section}:Email";
    private const string PasswordKey = $"{Section}:Password";
    private const int MinPasswordLength = 12;

    public static async Task SeedAsync(
        string connectionString,
        string role,
        bool hasUsersPerTenant,
        IConfiguration configuration,
        ILoggerFactory? loggerFactory,
        CancellationToken ct)
    {
        var logger = (loggerFactory ?? NullLoggerFactory.Instance).CreateLogger(typeof(FirstAdmin));
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(ct);
        // Two runs at the same moment: the second waits here and then finds the admin of the first.
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(ct);
        await LockAsync(connection, transaction, ct);
        if (await HasAdminAsync(connection, transaction, role, hasUsersPerTenant, ct))
            return;

        var email = configuration[EmailKey]?.Trim();
        var password = configuration[PasswordKey];
        if (string.IsNullOrEmpty(email) && string.IsNullOrEmpty(password))
        {
            LogNoAdmin(logger, EmailKey, PasswordKey);
            return;
        }

        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(password))
            throw new InvalidOperationException($"The first admin needs both {EmailKey} and {PasswordKey}.");

        if (password.Length < MinPasswordLength)
            throw new InvalidOperationException($"{PasswordKey} needs at least {MinPasswordLength} characters.");

        var id = Guid.CreateVersion7();
        var hash = Hash(configuration, password);
        await InsertAsync(connection, transaction, id, email, hash, role, hasUsersPerTenant, ct);
        await transaction.CommitAsync(ct);
        LogSeeded(logger, id);
    }

    private static string Hash(IConfiguration configuration, string password)
    {
        var options = new PasswordHashingOptions();
        configuration.GetSection(PasswordHashingOptions.Section).Bind(options);
        using var hashes = new PasswordHashes(options);
        return hashes.Hash(password);
    }

    private static async Task LockAsync(SqlConnection connection, SqlTransaction transaction, CancellationToken ct)
    {
        await using var command = new SqlCommand(
            """
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = N'moderato-identity-first-admin', @LockMode = 'Exclusive',
                @LockTimeout = 30000;
            IF @result < 0 THROW 50000, N'Another Migrator is adding the first admin; run this one again.', 1;
            """,
            connection,
            transaction);
        await command.ExecuteNonQueryAsync(ct);
    }

    // An admin of a tenant is no admin of the platform.
    private static async Task<bool> HasAdminAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        string role,
        bool hasUsersPerTenant,
        CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        if (hasUsersPerTenant)
            command.CommandText = HasPlatformAdminSql;
        else
            command.CommandText = HasAdminSql;

        command.Parameters.AddWithValue("@roleClaim", ClaimTypes.Role);
        command.Parameters.AddWithValue("@role", role);
        return await command.ExecuteScalarAsync(ct) is not null;
    }

    private static async Task InsertAsync(
        SqlConnection connection,
        SqlTransaction transaction,
        Guid id,
        string email,
        string passwordHash,
        string role,
        bool hasUsersPerTenant,
        CancellationToken ct)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        if (hasUsersPerTenant)
            command.CommandText = InsertPlatformAdminSql;
        else
            command.CommandText = InsertAdminSql;

        command.Parameters.AddWithValue("@id", id);
        command.Parameters.AddWithValue("@email", email);
        command.Parameters.AddWithValue("@normalized", new UpperInvariantLookupNormalizer().NormalizeName(email));
        command.Parameters.AddWithValue("@hash", passwordHash);
        command.Parameters.AddWithValue("@stamp", Guid.NewGuid().ToString());
        command.Parameters.AddWithValue("@roleClaim", ClaimTypes.Role);
        command.Parameters.AddWithValue("@role", role);
        await command.ExecuteNonQueryAsync(ct);
    }

    private const string RoleOfUser = """
        (EXISTS (SELECT 1 FROM [identity].[AspNetUserClaims] c
                WHERE c.[UserId] = u.[Id] AND c.[ClaimType] = @roleClaim AND c.[ClaimValue] = @role)
            OR EXISTS (SELECT 1 FROM [identity].[AppUserRoles] r WHERE r.[UserId] = u.[Id] AND r.[Role] = @role))
        """;

    private const string HasAdminSql = $"SELECT TOP (1) 1 FROM [identity].[AspNetUsers] u WHERE {RoleOfUser};";

    private const string HasPlatformAdminSql =
        $"SELECT TOP (1) 1 FROM [identity].[AspNetUsers] u WHERE u.[TenantId] IS NULL AND {RoleOfUser};";

    private const string Taken =
        "THROW 50000, N'The e-mail address of the first admin belongs to an account without the admin role: that "
        + "account is not changed. Choose another address, or give the account the role.', 1;";

    private const string InsertSql = $"""
            {Taken}
        INSERT INTO [identity].[AspNetUsers] ([Id], [UserName], [NormalizedUserName], [Email], [NormalizedEmail],
            [EmailConfirmed], [PasswordHash], [SecurityStamp], [ConcurrencyStamp], [PhoneNumberConfirmed],
            [TwoFactorEnabled], [LockoutEnabled], [AccessFailedCount], [DisplayName], [IsEnabled], [HasOneTimePassword])
        VALUES (@id, @email, @normalized, @email, @normalized, 1, @hash, @stamp, @stamp, 0, 0, 1, 0, @email, 1, 1);
        INSERT INTO [identity].[AspNetUserClaims] ([UserId], [ClaimType], [ClaimValue])
        VALUES (@id, @roleClaim, @role);
        """;

    private const string InsertAdminSql = $"""
        IF EXISTS (SELECT 1 FROM [identity].[AspNetUsers] WHERE [NormalizedUserName] = @normalized)
        {InsertSql}
        """;

    private const string InsertPlatformAdminSql = $"""
        IF EXISTS (SELECT 1 FROM [identity].[AspNetUsers]
            WHERE [TenantId] IS NULL AND [NormalizedUserName] = @normalized)
        {InsertSql}
        """;

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "The first admin is added with user ID {UserId}. After the first sign-in: remove the first admin's "
            + "password from the Migrator's configuration")]
    private static partial void LogSeeded(ILogger logger, Guid userId);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "No local account has the admin role; set {EmailKey} and {PasswordKey} to add the first admin")]
    private static partial void LogNoAdmin(ILogger logger, string emailKey, string passwordKey);
}
