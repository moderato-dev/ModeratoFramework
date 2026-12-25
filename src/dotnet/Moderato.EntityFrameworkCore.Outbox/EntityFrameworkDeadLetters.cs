using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moderato.Context;
using Moderato.Messaging.Abstractions;

namespace Moderato.EntityFrameworkCore.Outbox;

// A dead letter is an outbox row without a retry time. Replay and discard are one conditional UPDATE/DELETE: the row
// that changes is handled once, whoever else asks at the same moment. The relay then sends the replayed message with
// its stored context, so it runs in the tenant of the message.
internal sealed class EntityFrameworkDeadLetters(
    DbContext db,
    TimeProvider time
) : IDeadLetters
{
    private static readonly JsonSerializerOptions HeaderOptions = new(JsonSerializerDefaults.General);

    public async Task<IReadOnlyList<DeadLetterEntry>> ListAsync(int take, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(take, 1);
        var rows = await db.Set<OutboxMessageRow>()
            .AsNoTracking()
            .Where(r => r.RetryAt == null)
            .OrderBy(r => r.OccurredAt)
            .ThenBy(r => r.Sequence)
            .Take(take)
            .Select(r => new { r.MessageId, r.Type, r.OccurredAt, r.LastError, r.FailedAttempts, r.Source, r.Headers })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return [
            .. rows.Select(
                r => new DeadLetterEntry(
                    r.MessageId.ToString("D", CultureInfo.InvariantCulture),
                    r.Type,
                    r.OccurredAt,
                    r.LastError ?? string.Empty,
                    r.FailedAttempts,
                    r.Source,
                    JsonSerializer.Deserialize<Dictionary<string, string>>(r.Headers, HeaderOptions)
                        ?.GetValueOrDefault(ContextHeaders.TenantId)))
        ];
    }

    public async Task<DeadLetterContent?> GetContentAsync(string id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var messageId))
        {
            return null;
        }

        var body = await db.Set<OutboxMessageRow>()
            .AsNoTracking()
            .Where(r => r.MessageId == messageId && r.RetryAt == null)
            .Select(r => r.Body)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
        return body is null ? null : new DeadLetterContent(id, Encoding.UTF8.GetString(body));
    }

    public async Task<bool> ReplayAsync(string id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var messageId))
        {
            return false;
        }

        var now = time.GetUtcNow();
        var changed = await db.Set<OutboxMessageRow>()
            .Where(r => r.MessageId == messageId && r.RetryAt == null)
            .ExecuteUpdateAsync(
                row => row
                    .SetProperty(r => r.RetryAt, now)
                    .SetProperty(r => r.FailedAttempts, 0)
                    .SetProperty(r => r.LastError, (string?)null)
                    .SetProperty(r => r.LeasedUntil, (DateTimeOffset?)null),
                cancellationToken)
            .ConfigureAwait(false);
        return changed == 1;
    }

    public async Task<bool> DiscardAsync(string id, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(id, out var messageId))
        {
            return false;
        }

        var changed = await db.Set<OutboxMessageRow>()
            .Where(r => r.MessageId == messageId && r.RetryAt == null)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
        return changed == 1;
    }
}
