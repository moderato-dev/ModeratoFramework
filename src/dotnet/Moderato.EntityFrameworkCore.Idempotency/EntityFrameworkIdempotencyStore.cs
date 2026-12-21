using System.Data;
using System.Globalization;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Moderato.Idempotency.Abstractions;

namespace Moderato.EntityFrameworkCore.Idempotency;

/// <summary>
/// <see cref="IIdempotencyStore"/> over a module's DbContext on SQL Server, in one transaction per request (package
/// doc, "store contract"): <see cref="BeginAsync"/> begins it and inserts the pending row; the handler's
/// <c>SaveChanges</c> joins it; <see cref="CompleteAsync"/> writes the response and commits; <see cref="AbandonAsync"/>
/// rolls back. A crash or a disposed scope rolls back in the database: no pending row outlives its request.
/// </summary>
/// <param name="db">The scope's DbContext of the module (maps the table with
/// <see cref="IdempotencyModelBuilderExtensions.ApplyModeratoIdempotency"/>).</param>
/// <param name="time">The clock of expiry.</param>
/// <param name="lockTimeout">How long the claim waits for another request's uncommitted claim.</param>
internal sealed class EntityFrameworkIdempotencyStore(
    DbContext db,
    TimeProvider time,
    TimeSpan lockTimeout
) : IIdempotencyStore
{
    private const int DuplicateKey = 2627;
    private const int DuplicateIndexKey = 2601;
    private const int LockRequestTimeout = 1222;

    private IDbContextTransaction? _transaction;
    private string? _claimedId;

    /// <inheritdoc/>
    public async Task<IdempotencyClaim> BeginAsync(IdempotencyRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (db.Database.CreateExecutionStrategy().RetriesOnFailure)
        {
            throw new InvalidOperationException(
                $"{db.GetType().Name} uses a retrying execution strategy (EnableRetryOnFailure), which does not allow "
                + "the idempotency "
                + "store's transaction. Configure the module's DbContext without it: the client's retry with the same "
                    + "Idempotency-Key is the retry.");
        }

        if (_transaction is not null || db.Database.CurrentTransaction is not null)
        {
            throw new InvalidOperationException(
                $"{db.GetType().Name} is already in a transaction: the idempotency store begins the request's "
                + "transaction itself, once per unit of work.");
        }

        var sql = Statements.For(db);
        var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.ReadCommitted,
            cancellationToken).ConfigureAwait(false);
        try
        {
            var claim = await ClaimAsync(sql, request, cancellationToken).ConfigureAwait(false);
            if (claim.Status == IdempotencyClaimStatus.Claimed)
            {
                (_transaction, _claimedId) = (transaction, request.Key.Id);
                return claim;
            }

            await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
            await transaction.DisposeAsync().ConfigureAwait(false);
            return claim;
        }
        catch
        {
            await transaction.DisposeAsync().ConfigureAwait(false);   // rolls back
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task CompleteAsync(
        IdempotencyKey key,
        IdempotentResponse response,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(response);
        var transaction = Claimed(key);

        try
        {
            var headers = JsonSerializer.Serialize(response.Headers);
            var body = response.Body.ToArray();
            var updated = await db.Set<IdempotencyRecordRow>()
                .Where(record => record.Id == key.Id && record.StatusCode == null)
                .ExecuteUpdateAsync(record => record
                    .SetProperty(r => r.StatusCode, response.StatusCode)
                    .SetProperty(r => r.ResponseHeaders, headers)
                    .SetProperty(r => r.ResponseBody, body), cancellationToken)
                .ConfigureAwait(false);
            if (updated != 1)
            {
                throw new InvalidOperationException(
                    $"The pending idempotency record of {key.Endpoint} is gone: the claim cannot be completed.");
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await EndAsync().ConfigureAwait(false);
        }
    }

    /// <inheritdoc/>
    public async Task AbandonAsync(IdempotencyKey key, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_claimedId is not null && !string.Equals(_claimedId, key.Id, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Only the key this store claimed can be abandoned.");
        }

        try
        {
            if (_transaction is not null)
                await _transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            await EndAsync().ConfigureAwait(false);
            db.ChangeTracker.Clear();   // the handler's rolled-back changes must not be saved by a later SaveChanges
        }
    }

    private async Task<IdempotencyClaim> ClaimAsync(
        Statements sql,
        IdempotencyRequest request,
        CancellationToken cancellationToken)
    {
        var id = request.Key.Id;
        var now = time.GetUtcNow();
        var milliseconds = Math.Max(1, (long)Math.Ceiling(lockTimeout.TotalMilliseconds));
        await db.Database.ExecuteSqlRawAsync(Statements.SetLockTimeout(milliseconds), cancellationToken).ConfigureAwait(
            false);
        try
        {
            await db.Database.ExecuteSqlRawAsync(
                sql.DeleteExpired,
                [Parameter("@id", id), Parameter("@now", now)],
                cancellationToken)
                .ConfigureAwait(false);
            try
            {
                await db.Database.ExecuteSqlRawAsync(sql.InsertPending,
                    [
                        Parameter("@id", id),
                        Parameter("@tenantId", request.Key.TenantId),
                        Parameter("@userId", request.Key.UserId),
                        Parameter("@endpoint", request.Key.Endpoint),
                        Parameter("@key", request.Key.Key),
                        Parameter("@requestHash", request.RequestHash),
                        Parameter("@expiresAt", request.ExpiresAt),
                    ], cancellationToken).ConfigureAwait(false);
                return IdempotencyClaim.Claimed;
            }
            catch (SqlException exception) when (exception.Number is DuplicateKey or DuplicateIndexKey)
            {
                return await ReadCommittedAsync(id, request.RequestHash, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (SqlException exception) when (exception.Number == LockRequestTimeout)
        {
            // another transaction's uncommitted claim (or expiry delete) of this key
            return IdempotencyClaim.InFlight;
        }
        finally
        {
            await ResetLockTimeoutAsync().ConfigureAwait(false);
        }
    }

    private async Task<IdempotencyClaim> ReadCommittedAsync(
        string id,
        string requestHash,
        CancellationToken cancellationToken)
    {
        var record = await db.Set<IdempotencyRecordRow>().AsNoTracking()
            .Where(r => r.Id == id)
            .Select(r => new { r.RequestHash, r.StatusCode, r.ResponseHeaders, r.ResponseBody })
            .SingleOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

        // Gone (deleted by retention meanwhile) or committed without a response (a handler that committed itself):
        // retry later.
        if (record?.StatusCode is not { } status)
            return IdempotencyClaim.InFlight;

        if (!string.Equals(record.RequestHash, requestHash, StringComparison.Ordinal))
            return IdempotencyClaim.KeyReused;

        var headers = record.ResponseHeaders is null
            ? []
            : JsonSerializer.Deserialize<Dictionary<string, string>>(record.ResponseHeaders) ?? [];
        return IdempotencyClaim.Completed(new IdempotentResponse(
            status,
            new Dictionary<string, string>(headers, StringComparer.OrdinalIgnoreCase),
            record.ResponseBody ?? []));
    }

    // The handler runs in this session after the claim: it must not inherit the short lock timeout.
    private async Task ResetLockTimeoutAsync()
    {
        if (db.Database.GetDbConnection().State == ConnectionState.Open)
            await db.Database.ExecuteSqlRawAsync(Statements.ResetLockTimeout, CancellationToken.None).ConfigureAwait(
                false);
    }

    private IDbContextTransaction Claimed(IdempotencyKey key) =>
        _transaction is not null && string.Equals(_claimedId, key.Id, StringComparison.Ordinal)
            ? _transaction
            : throw new InvalidOperationException(
                "Only a key this store claimed and did not complete or abandon can be completed.");

    private async Task EndAsync()
    {
        if (_transaction is not null)
            await _transaction.DisposeAsync().ConfigureAwait(false);
        (_transaction, _claimedId) = (null, null);
    }

    private static SqlParameter Parameter(string name, object? value) => new(name, value ?? DBNull.Value);

    /// <summary>
    /// The statements for the table as the module's model maps it (schema = the module's default schema).
    /// </summary>
    private sealed record Statements(string DeleteExpired, string InsertPending)
    {
        public const string ResetLockTimeout = "SET LOCK_TIMEOUT -1";

        public static Statements For(DbContext db)
        {
            var entity = db.Model.FindEntityType(typeof(IdempotencyRecordRow))
                ?? throw new InvalidOperationException(
                    $"{db.GetType().Name} does not map the idempotency records: call "
                    + "modelBuilder.ApplyModeratoIdempotency() in OnModelCreating.");
            var table = $"[{entity.GetSchema() ?? "dbo"}].[{entity.GetTableName()}]";
            return new Statements(
                $"DELETE FROM {table} WHERE [Id] = @id AND [ExpiresAt] <= @now",
                $"INSERT INTO {table} ([Id], [TenantId], [UserId], [Endpoint], [IdempotencyKey], [RequestHash], "
                + "[ExpiresAt]) "
                + "VALUES (@id, @tenantId, @userId, @endpoint, @key, @requestHash, @expiresAt)");
        }

        public static string SetLockTimeout(long milliseconds) =>
            string.Create(CultureInfo.InvariantCulture, $"SET LOCK_TIMEOUT {milliseconds}");
    }
}
