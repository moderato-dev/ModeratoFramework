using Microsoft.Data.SqlClient;

namespace Moderato.AspNetCore.Bff.SqlServer;

// The sessions of users the app does not store, such as Windows accounts: only their ID at the provider. A module that
// knows its users (identity) keeps theirs itself.
internal sealed class SqlUserSessions(
    string connectionString,
    TimeProvider time
) : IUserSessions
{
    // Not every request writes: the time of the last one is some minutes exact.
    private static readonly TimeSpan SeenInterval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan KeptFor = TimeSpan.FromDays(90);

    // Every sign-in also deletes some old rows, so no job is needed.
    public async Task<bool> StartAsync(NewUserSession session, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(session);
        var now = time.GetUtcNow();
        await ExecuteAsync(
            """
            DELETE TOP (100) FROM [bff].[UserSessions]
            WHERE [SignedInAt] < @old AND ([EndedAt] IS NOT NULL OR [ExpiresAt] < @now);
            INSERT INTO [bff].[UserSessions]
                ([Id], [SessionId], [UserId], [TenantId], [Scheme], [UserAgent], [IpAddress],
                 [SignedInAt], [LastSeenAt], [ExpiresAt])
            VALUES (@id, @sessionId, @userId, @tenantId, @scheme, @userAgent, @ipAddress, @now, @now, @expiresAt);
            """,
            ct,
            ("@old", now - KeptFor),
            ("@now", now),
            ("@id", Guid.CreateVersion7(now)),
            ("@sessionId", session.SessionId),
            ("@userId", session.UserId),
            ("@tenantId", session.TenantId?.Value),
            ("@scheme", session.Scheme),
            ("@userAgent", session.UserAgent),
            ("@ipAddress", session.IpAddress),
            ("@expiresAt", session.ExpiresAt));
        return true;
    }

    public async Task<bool> ContinueAsync(string sessionId, DateTimeOffset expiresAt, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        await using var connection = await OpenAsync(ct);
        await using var command = Command(
            connection,
            """
            UPDATE [bff].[UserSessions] SET [LastSeenAt] = @now, [ExpiresAt] = @expiresAt
            WHERE [SessionId] = @sessionId AND [EndedAt] IS NULL AND ([LastSeenAt] <= @due OR [ExpiresAt] < @soon);
            SELECT COUNT(*) FROM [bff].[UserSessions] WHERE [SessionId] = @sessionId AND [EndedAt] IS NULL;
            """,
            ("@sessionId", sessionId),
            ("@now", now),
            ("@expiresAt", expiresAt),
            ("@due", now - SeenInterval),
            ("@soon", now + SeenInterval));
        return (int)(await command.ExecuteScalarAsync(ct))! > 0;
    }

    public async Task EndAsync(IReadOnlyCollection<string> sessionIds, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(sessionIds);
        var now = time.GetUtcNow();
        foreach (var id in sessionIds)
        {
            await ExecuteAsync(
                """
                UPDATE [bff].[UserSessions] SET [EndedAt] = @now
                WHERE [SessionId] = @sessionId AND [EndedAt] IS NULL;
                """,
                ct,
                ("@now", now),
                ("@sessionId", id));
        }
    }

    public async Task<IReadOnlyList<UserSession>> ListAsync(string userId, CancellationToken ct)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = Command(
            connection,
            """
            SELECT [Id], [SessionId], [Scheme], [SignedInAt], [LastSeenAt], [IsOpen], [UserAgent], [IpAddress]
            FROM (
                SELECT *, ROW_NUMBER() OVER (PARTITION BY [IsOpen] ORDER BY [SignedInAt] DESC) AS [Number]
                FROM (
                    SELECT *, CAST(IIF([EndedAt] IS NULL AND [ExpiresAt] > @now, 1, 0) AS bit) AS [IsOpen]
                    FROM [bff].[UserSessions] WHERE [UserId] = @userId
                ) AS [Own]
            ) AS [Numbered]
            WHERE [IsOpen] = 1 OR [Number] <= 100
            ORDER BY [SignedInAt] DESC;
            """,
            ("@userId", userId),
            ("@now", time.GetUtcNow()));
        await using var reader = await command.ExecuteReaderAsync(ct);
        var sessions = new List<UserSession>();
        while (await reader.ReadAsync(ct))
        {
            sessions.Add(new UserSession(
                reader.GetGuid(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetDateTimeOffset(3),
                reader.GetDateTimeOffset(4),
                reader.GetBoolean(5))
            {
                UserAgent = await reader.IsDBNullAsync(6, ct) ? null : reader.GetString(6),
                IpAddress = await reader.IsDBNullAsync(7, ct) ? null : reader.GetString(7),
            });
        }

        return sessions;
    }

    private async Task ExecuteAsync(string sql, CancellationToken ct, params (string Name, object? Value)[] values)
    {
        await using var connection = await OpenAsync(ct);
        await using var command = Command(connection, sql, values);
        await command.ExecuteNonQueryAsync(ct);
    }

    private async Task<SqlConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqlConnection(connectionString);
        try
        {
            await connection.OpenAsync(ct);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync();
            throw;
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Security",
        "CA2100",
        Justification = "Only the constant texts above; every value is a parameter.")]
    private static SqlCommand Command(
        SqlConnection connection,
        string sql,
        params (string Name, object? Value)[] values)
    {
        var command = new SqlCommand(sql, connection);
        foreach (var (name, value) in values)
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        return command;
    }
}
