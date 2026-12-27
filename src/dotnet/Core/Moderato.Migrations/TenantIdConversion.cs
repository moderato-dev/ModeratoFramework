using System.Data;
using System.Diagnostics.CodeAnalysis;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Moderato.Idempotency.Abstractions;

namespace Moderato.Migrations;

// Runs in the migration's transaction: a text without a tenant leaves the schema as it was.
internal sealed class TenantIdConversion(
    IDbConnection connection,
    IDbTransaction transaction,
    string schema,
    IReadOnlyDictionary<string, Guid> tenants
)
{
    private const string TenantHeader = "tenant-id";
    private const string TenantProperty = "tenantId";
    private const string AuditTypeSuffix = ".audit-recorded.v1";
    private const string OutboxTable = "OutboxMessages";
    private const string IdempotencyTable = "IdempotencyRecords";

    // Stored messages keep their readable text: the default encoder escapes every non-ASCII character.
    private static readonly JsonSerializerOptions Json = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    // With a framework history the waiting messages have their GUIDs already: beside the texts still here, those would
    // look like two tenants with one id.
    public void Run() =>
        Convert(TextColumns(), Exists(ModuleVersionTable.FrameworkTableName) ? [] : MessagesWithText());

    public void RunOnOutbox() => ConvertFrameworkTable([], MessagesWithText());

    public void RunOnIdempotencyRecords() =>
        ConvertFrameworkTable([.. TextColumns().Where(column => column.Table == IdempotencyTable)], []);

    // The module's own tables come later, in its migration: a mapping that would merge their tenants stops here too.
    private void ConvertFrameworkTable(List<TextColumn> columns, List<StoredMessage> messages)
    {
        var isTextLeft = columns.Count > 0
            || messages.Any(message => message.RequiredTexts.Any(text => !Guid.TryParse(text, out _)));
        if (!isTextLeft)
            return;

        ThrowIfShared(
            TextColumns().SelectMany(column => TextsIn(column.Table))
                .Concat(messages.SelectMany(message => message.RequiredTexts))
                .Distinct(StringComparer.Ordinal)
                .Where(text => IdOf(text) is not null)
                .ToDictionary(text => text, IdOf, StringComparer.Ordinal));
        Convert(columns, messages);
    }

    private void Convert(List<TextColumn> columns, List<StoredMessage> messages)
    {
        var texts = columns.SelectMany(column => TextsIn(column.Table))
            .Concat(messages.SelectMany(message => message.RequiredTexts))
            .Distinct(StringComparer.Ordinal)
            .ToDictionary(text => text, IdOf, StringComparer.Ordinal);
        ThrowIfUnknown(texts);
        ThrowIfShared(texts);

        foreach (var column in columns)
            Convert(column, texts);
        foreach (var message in messages)
            Rewrite(message);
        if (columns.Any(column => column.Table == IdempotencyTable))
            RenewIdempotencyKeys();
    }

    // Older text ids could already be a GUID: those stay.
    private Guid? IdOf(string text) =>
        tenants.TryGetValue(text, out var id) ? id : Guid.TryParse(text, out var guid) ? guid : null;

    private void ThrowIfUnknown(Dictionary<string, Guid?> texts)
    {
        var unknown = texts.Where(text => text.Value is null).Select(text => $"'{text.Key}'").Order().ToArray();
        if (unknown.Length == 0)
            return;

        throw new InvalidOperationException(
            $"{ConfiguredTenantIds.Section} has no tenant with slug {string.Join(", ", unknown)}, but schema "
            + $"'{schema}' has data of it. Configure each in the Migrator: the old text as Slug, a new GUID as Id.");
    }

    // A text that is already a GUID can be the id another text gets.
    private void ThrowIfShared(Dictionary<string, Guid?> texts)
    {
        var shared = texts.GroupBy(text => text.Value, text => $"'{text.Key}'")
            .Where(group => group.Count() > 1)
            .Select(group => $"id '{group.Key}' to more than one old text "
                + $"({string.Join(", ", group.Order(StringComparer.Ordinal))})")
            .ToArray();
        if (shared.Length == 0)
            return;

        throw new InvalidOperationException(
            $"{ConfiguredTenantIds.Section} gives {string.Join(", ", shared)} in schema '{schema}': their data would "
            + "become one tenant. Give each old text its own GUID.");
    }

    private List<TextColumn> TextColumns() => Query(
        """
        SELECT t.name, c.is_nullable FROM sys.columns c JOIN sys.tables t ON t.object_id = c.object_id
        WHERE SCHEMA_NAME(t.schema_id) = @schema AND c.name = 'TenantId'
            AND TYPE_NAME(c.system_type_id) IN ('varchar', 'nvarchar', 'char', 'nchar')
        """,
        row => new TextColumn(row.GetString(0), row.GetBoolean(1)),
        ("@schema", schema));

    private List<string> TextsIn(string table) => Query(
        $"SELECT DISTINCT RTRIM([TenantId]) FROM {Name(table)} WHERE [TenantId] IS NOT NULL",
        row => row.GetString(0));

    private void Convert(TextColumn column, Dictionary<string, Guid?> texts)
    {
        var table = Name(column.Table);
        var indexes = IndexesOn(column.Table);
        foreach (var index in indexes)
            Execute(index.Drop);
        foreach (var (text, id) in texts)
        {
            Execute(
                $"UPDATE {table} SET [TenantId] = @id WHERE [TenantId] = @text",
                ("@id", id!.Value.ToString()),
                ("@text", text));
        }

        var nullability = column.IsNullable ? "NULL" : "NOT NULL";
        Execute($"ALTER TABLE {table} ALTER COLUMN [TenantId] uniqueidentifier {nullability}");
        foreach (var index in Enumerable.Reverse(indexes))
            Execute(index.Create);
    }

    // The clustered index last to drop and first to create: the others would be rebuilt twice.
    private List<IndexScript> IndexesOn(string table) => Query(
        """
        SELECT
            CASE WHEN i.is_primary_key = 1 OR i.is_unique_constraint = 1
                THEN CONCAT('ALTER TABLE ', n.name, ' DROP CONSTRAINT ', QUOTENAME(i.name))
                ELSE CONCAT('DROP INDEX ', QUOTENAME(i.name), ' ON ', n.name) END,
            CONCAT(
                CASE WHEN i.is_primary_key = 1
                    THEN CONCAT('ALTER TABLE ', n.name, ' ADD CONSTRAINT ', QUOTENAME(i.name), ' PRIMARY KEY ', d.kind)
                WHEN i.is_unique_constraint = 1
                    THEN CONCAT('ALTER TABLE ', n.name, ' ADD CONSTRAINT ', QUOTENAME(i.name), ' UNIQUE ', d.kind)
                ELSE CONCAT('CREATE ', IIF(i.is_unique = 1, 'UNIQUE ', ''), d.kind, ' INDEX ', QUOTENAME(i.name),
                    ' ON ', n.name) END,
                ' (', k.names, ')', ' INCLUDE (' + x.names + ')', ' WHERE ' + i.filter_definition)
        FROM sys.indexes i
        CROSS APPLY (SELECT CONCAT(QUOTENAME(@schema), '.', QUOTENAME(@table)) AS name) n
        CROSS APPLY (SELECT i.type_desc COLLATE DATABASE_DEFAULT AS kind) d
        CROSS APPLY (
            SELECT STRING_AGG(CAST(QUOTENAME(COL_NAME(c.object_id, c.column_id)) + IIF(c.is_descending_key = 1, ' DESC', '')
                AS nvarchar(max)), ', ') WITHIN GROUP (ORDER BY c.key_ordinal) AS names
            FROM sys.index_columns c
            WHERE c.object_id = i.object_id AND c.index_id = i.index_id AND c.is_included_column = 0) k
        CROSS APPLY (
            SELECT STRING_AGG(CAST(QUOTENAME(COL_NAME(c.object_id, c.column_id)) AS nvarchar(max)), ', ')
                WITHIN GROUP (ORDER BY c.index_column_id) AS names
            FROM sys.index_columns c
            WHERE c.object_id = i.object_id AND c.index_id = i.index_id AND c.is_included_column = 1) x
        WHERE i.object_id = OBJECT_ID(n.name) AND i.type IN (1, 2) AND EXISTS (
            SELECT 1 FROM sys.index_columns c
            WHERE c.object_id = i.object_id AND c.index_id = i.index_id AND COL_NAME(c.object_id, c.column_id) = 'TenantId')
        ORDER BY i.type DESC, i.index_id
        """,
        row => new IndexScript(row.GetString(0), row.GetString(1)),
        ("@schema", schema),
        ("@table", table));

    private List<StoredMessage> MessagesWithText()
    {
        if (!Exists(OutboxTable))
            return [];

        return
        [
            .. Query(
                $"SELECT [Sequence], [Type], [Headers], [Body] FROM {Name(OutboxTable)}",
                row => new StoredMessage(
                    row.GetInt64(0),
                    row.GetString(1),
                    Parse(row.GetString(2)),
                    Parse((byte[])row.GetValue(3))))
                .Where(message => message.Header is not null || message.Property is not null)
        ];
    }

    // Other events can name a tenant of another system: only a known text becomes an id.
    private void Rewrite(StoredMessage message)
    {
        if (message.Header is { } header)
        {
            message.Headers![TenantHeader] = IdOf(header)!.Value.ToString();
            Execute(
                $"UPDATE {Name(OutboxTable)} SET [Headers] = @headers WHERE [Sequence] = @sequence",
                ("@headers", message.Headers.ToJsonString(Json)),
                ("@sequence", message.Sequence));
        }

        if (message.Property is { } property && IdOf(property) is { } id)
        {
            message.Body![TenantProperty] = id.ToString();
            Execute(
                $"UPDATE {Name(OutboxTable)} SET [Body] = @body WHERE [Sequence] = @sequence",
                ("@body", JsonSerializer.SerializeToUtf8Bytes(message.Body, Json)),
                ("@sequence", message.Sequence));
        }
    }

    private void RenewIdempotencyKeys()
    {
        var records = Query(
            $"SELECT [Id], [TenantId], [UserId], [Endpoint], [IdempotencyKey] FROM {Name(IdempotencyTable)} "
            + "WHERE [TenantId] IS NOT NULL",
            row => (Id: row.GetString(0), Key: new IdempotencyKey(
                row.GetGuid(1),
                row.IsDBNull(2) ? null : row.GetString(2),
                row.GetString(3),
                row.GetString(4))));
        foreach (var (id, key) in records)
        {
            Execute(
                $"UPDATE {Name(IdempotencyTable)} SET [Id] = @new WHERE [Id] = @old",
                ("@new", key.Id),
                ("@old", id));
        }
    }

    private bool Exists(string table) =>
        Query("SELECT 1 WHERE OBJECT_ID(@table) IS NOT NULL", _ => true, ("@table", Name(table))).Count > 0;

    private string Name(string table) => $"[{schema}].[{table.Replace("]", "]]", StringComparison.Ordinal)}]";

    private static JsonObject? Parse(string json) => JsonNode.Parse(json) as JsonObject;

    // A body can hold anything: only a JSON object can name a tenant.
    private static JsonObject? Parse(byte[] body)
    {
        try
        {
            return JsonNode.Parse(body) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private void Execute(string sql, params (string Name, object? Value)[] parameters)
    {
        using var command = Command(sql, parameters);
        command.ExecuteNonQuery();
    }

    private List<T> Query<T>(
        string sql,
        Func<IDataReader, T> read,
        params (string Name, object? Value)[] parameters)
    {
        using var command = Command(sql, parameters);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
            rows.Add(read(reader));
        return rows;
    }

    [SuppressMessage(
        "Security",
        "CA2100",
        Justification = "Names come from sys.tables, quoted, and the checked schema; values are parameters.")]
    private IDbCommand Command(string sql, (string Name, object? Value)[] parameters)
    {
        var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        command.CommandTimeout = 0;   // a large table takes as long as it takes
        foreach (var (name, value) in parameters)
        {
            var parameter = command.CreateParameter();
            parameter.ParameterName = name;
            parameter.Value = value ?? DBNull.Value;
            command.Parameters.Add(parameter);
        }

        return command;
    }

    private sealed record TextColumn(string Table, bool IsNullable);

    private sealed record IndexScript(string Drop, string Create);

    private sealed record StoredMessage(
        long Sequence,
        string Type,
        JsonObject? Headers,
        JsonObject? Body
    )
    {
        public string? Header { get; } = Text(Headers, TenantHeader);

        public string? Property { get; } = Text(Body, TenantProperty);

        public IEnumerable<string> RequiredTexts =>
            new[]
            {
                Header,
                Type.EndsWith(AuditTypeSuffix, StringComparison.Ordinal) ? Property : null,
            }.OfType<string>();

        private static string? Text(JsonObject? json, string name) =>
            json?[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
    }
}
