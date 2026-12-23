using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace Moderato.Testing.Integration;

/// <summary>One message in a module's outbox, as a test checks it: the envelope the relay will send.</summary>
/// <param name="Type">The message type, e.g. <c>banking.account-opened.v1</c>.</param>
/// <param name="Source">The publishing module.</param>
/// <param name="Headers">Tenant, trace, audit scope and the other headers.</param>
/// <param name="Body">The JSON body.</param>
public sealed record OutboxMessageRow(
    string Type,
    string Source,
    IReadOnlyDictionary<string, string> Headers,
    JsonElement Body
);

/// <summary>
/// Reads a module's outbox with plain SQL (no EF Core): the framework's table <c>&lt;schema&gt;.OutboxMessages</c>.
/// </summary>
public static partial class OutboxReader
{
    /// <summary>
    /// The messages in <paramref name="schema"/>'s outbox, in the order they were published; only
    /// <paramref name="type"/> when given. The relay deletes what it sent: read before <c>RelayAsync</c>.
    /// </summary>
    /// <param name="database">The test database.</param>
    /// <param name="schema">The module's schema, e.g. <c>banking</c>.</param>
    /// <param name="type">Only this message type; <see langword="null"/> = all.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The messages.</returns>
    /// <exception cref="ArgumentException"><paramref name="schema"/> is not a plain identifier.</exception>
    [SuppressMessage(
        "Security",
        "CA2100",
        Justification = "The schema is checked to be a plain identifier; the type is a parameter.")]
    public static async Task<IReadOnlyList<OutboxMessageRow>> ReadOutboxAsync(
        this TestDatabase database, string schema, string? type = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(database);
        if (schema is null || !IdentifierRegex().IsMatch(schema))
            throw new ArgumentException(
                $"'{schema}' is not a plain schema name (letters, digits, underscores).",
                nameof(schema));

        // Same table as Moderato.EntityFrameworkCore.Outbox's OutboxTables.OutboxTableName, read without the module's
        // DbContext.
        var sql = $"SELECT [Type], [Source], [Headers], [Body] FROM [{schema}].[OutboxMessages]"
            + (type is null ? string.Empty : " WHERE [Type] = @type") + " ORDER BY [Sequence]";
        var rows = new List<OutboxMessageRow>();
        var connection = new SqlConnection(database.ConnectionString);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            var command = new SqlCommand(sql, connection);
            await using (command.ConfigureAwait(false))
            {
                if (type is not null)
                    command.Parameters.AddWithValue("@type", type);
                var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
                await using (reader.ConfigureAwait(false))
                {
                    while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    {
                        rows.Add(new OutboxMessageRow(
                            reader.GetString(0),
                            reader.GetString(1),
                            JsonSerializer.Deserialize<Dictionary<string, string>>(reader.GetString(2)) ?? [],
                            JsonElement.Parse((byte[])reader[3])));
                    }
                }
            }
        }

        return rows;
    }

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex IdentifierRegex();
}
