using System.Data;
using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Moderato.Testing.Integration.EntityFrameworkCore;

/// <summary>
/// The schema-vs-model test (ADR-0005): the migrations own the schema and the DbContext only maps it, so drift shows
/// here instead of in the first query that touches it. Run it once per DbContext, after the Migrator's code migrated
/// the test database. SQL Server.
/// </summary>
/// <remarks>
/// Not checked: non-unique indexes, foreign keys, check constraints, default values (only whether one exists),
/// collations, index filters and included columns, computed column expressions, views, and objects the model does not
/// map. Those are the migrations' own business; a query that depends on them shows it in the module's integration
/// tests.
/// </remarks>
public static class SchemaAssert
{
    private const string ColumnsQuery = """
        SELECT c.TABLE_SCHEMA, c.TABLE_NAME, c.COLUMN_NAME, c.DATA_TYPE, c.CHARACTER_MAXIMUM_LENGTH, c.NUMERIC_PRECISION,
            c.NUMERIC_SCALE, c.DATETIME_PRECISION, c.IS_NULLABLE,
            CASE WHEN c.COLUMN_DEFAULT IS NOT NULL OR c.DATA_TYPE = 'timestamp'
                OR COLUMNPROPERTY(OBJECT_ID(QUOTENAME(c.TABLE_SCHEMA) + '.' + QUOTENAME(c.TABLE_NAME)), c.COLUMN_NAME, 'IsIdentity') = 1
                OR COLUMNPROPERTY(OBJECT_ID(QUOTENAME(c.TABLE_SCHEMA) + '.' + QUOTENAME(c.TABLE_NAME)), c.COLUMN_NAME, 'IsComputed') = 1
                THEN 1 ELSE 0 END,
            CASE WHEN COLUMNPROPERTY(OBJECT_ID(QUOTENAME(c.TABLE_SCHEMA) + '.' + QUOTENAME(c.TABLE_NAME)), c.COLUMN_NAME, 'IsIdentity') = 1
                THEN 1 ELSE 0 END
        FROM INFORMATION_SCHEMA.COLUMNS c
        JOIN INFORMATION_SCHEMA.TABLES t ON t.TABLE_SCHEMA = c.TABLE_SCHEMA AND t.TABLE_NAME = c.TABLE_NAME AND t.TABLE_TYPE = 'BASE TABLE'
        """;

    private const string UniqueIndexesQuery = """
        SELECT s.name, t.name, i.name, CAST(i.is_primary_key AS int), c.name
        FROM sys.indexes i
        JOIN sys.tables t ON t.object_id = i.object_id
        JOIN sys.schemas s ON s.schema_id = t.schema_id
        JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 0
        JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
        WHERE i.is_unique = 1
        ORDER BY s.name, t.name, i.name, ic.key_ordinal
        """;

    private const string SequencesQuery =
        "SELECT SCHEMA_NAME(schema_id), name, TYPE_NAME(user_type_id), CAST(increment AS bigint) FROM sys.sequences";

    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    private static readonly HashSet<string> LengthTypes =
        new(StringComparer.Ordinal) { "char", "varchar", "nchar", "nvarchar", "binary", "varbinary" };

    private static readonly HashSet<string> PrecisionTypes =
        new(StringComparer.Ordinal) { "datetime2", "datetimeoffset", "time" };

    /// <summary>
    /// Fails unless the database matches the model of <typeparamref name="TDbContext"/>, resolved in a scope of
    /// <paramref name="services"/> (the host's: <c>api.Services</c>). See <see cref="MatchesModelAsync(DbContext)"/>.
    /// </summary>
    /// <typeparam name="TDbContext">The module's DbContext.</typeparam>
    /// <param name="services">The services that register the DbContext against the migrated database.</param>
    /// <returns>A task that completes when the schema was compared.</returns>
    public static async Task MatchesModelAsync<TDbContext>(IServiceProvider services)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        var scope = services.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
            await MatchesModelAsync(scope.ServiceProvider.GetRequiredService<TDbContext>()).ConfigureAwait(false);
    }

    /// <summary>
    /// Fails unless everything the model of <paramref name="context"/> maps exists in its database as mapped: tables;
    /// columns with their store type, nullability and identity (the model generates the value as identity, or sets it
    /// itself); the primary key; unique indexes and alternate keys (same columns, in order); sequences with their type
    /// and increment. Every NOT NULL column the model does not map needs a default (identity, computed, rowversion or a
    /// default constraint), so inserts through the model work. Unmapped tables (<c>VersionInfo</c>) and unmapped
    /// nullable columns (an expand step ahead of the code) pass. Names compare case-insensitively. The failure lists
    /// every difference. What is not checked: see the remarks of <see cref="SchemaAssert"/>.
    /// </summary>
    /// <param name="context">The DbContext, connected to the migrated database.</param>
    /// <returns>A task that completes when the schema was compared.</returns>
    public static async Task MatchesModelAsync(DbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var model = context.GetService<IDesignTimeModel>().Model;
        var defaultSchema = model.GetDefaultSchema() ?? "dbo";
        var schema = await ReadSchemaAsync(context, TestContext.Current.CancellationToken).ConfigureAwait(false);

        var differences = new List<string>();
        foreach (var table in model.GetRelationalModel().Tables.OrderBy(t => t.Schema, StringComparer.Ordinal).ThenBy(
            t => t.Name,
            StringComparer.Ordinal))
            CompareTable(table, table.Schema ?? defaultSchema, schema, differences);

        foreach (var sequence in model.GetSequences())
        {
            var name = $"{sequence.Schema ?? defaultSchema}.{sequence.Name}";
            if (!schema.Sequences.TryGetValue(name, out var stored))
            {
                differences.Add($"sequence {name} is missing");
                continue;
            }

            var expected =
                $"{SequenceType(sequence.Type)} increment "
                + $"{sequence.IncrementBy.ToString(CultureInfo.InvariantCulture)}";
            if (!Names.Equals(expected, stored))
                differences.Add($"sequence {name}: model {expected}, database {stored}");
        }

        if (differences.Count > 0)
        {
            Assert.Fail("The database schema does not match the EF Core model of "
                + $"{context.GetType().Name}:{Environment.NewLine}- "
                + string.Join($"{Environment.NewLine}- ", differences));
        }
    }

    /// <summary>
    /// Fails when a text column of <typeparamref name="TDbContext"/> is unbounded (<c>nvarchar(max)</c>) without saying
    /// so: every column stored as text needs a length (<c>HasMaxLength</c>, or the default of
    /// <c>ConfigureConventions</c>) or an explicit <c>HasColumnType("nvarchar(max)")</c>. Counts what the default for
    /// <c>string</c> properties misses too: enums and value objects converted to text, and primitive collections. Not
    /// the column of a <c>ToJson()</c> mapping. Reads the model only: no database needed. The failure lists every
    /// column.
    /// </summary>
    /// <typeparam name="TDbContext">The module's DbContext.</typeparam>
    /// <param name="services">The services that register the DbContext (the host's); the connection string may be a
    /// placeholder.</param>
    public static void EveryStringColumnHasALength<TDbContext>(IServiceProvider services)
        where TDbContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(services);
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<TDbContext>();
        var model = context.GetService<IDesignTimeModel>().Model;
        var defaultSchema = model.GetDefaultSchema() ?? "dbo";

        var unbounded = model.GetRelationalModel().Tables
            .SelectMany(table => table.Columns)
            .Where(IsUnboundedByAccident)
            .Select(column =>
                $"column {column.Table.Schema ?? defaultSchema}.{column.Table.Name}.{column.Name}: {column.StoreType}")
            .Order(StringComparer.Ordinal)
            .ToList();
        if (unbounded.Count > 0)
        {
            Assert.Fail($"Text columns of {typeof(TDbContext).Name} without a length (HasMaxLength, or "
                + "HasColumnType(\"nvarchar(max)\") when it is deliberate):"
                + $"{Environment.NewLine}- {string.Join($"{Environment.NewLine}- ", unbounded)}");
        }
    }

    private static bool IsUnboundedByAccident(IColumn column) =>
        column.StoreType is "nvarchar(max)" or "varchar(max)"
        && column.PropertyMappings.Count > 0
        && column.PropertyMappings.All(
            mapping => mapping.Property.FindAnnotation(RelationalAnnotationNames.ColumnType)?.Value is null);

    private static void CompareTable(ITable table, string schemaName, DatabaseSchema schema, List<string> differences)
    {
        var tableName = $"{schemaName}.{table.Name}";
        if (!schema.Columns.TryGetValue(tableName, out var stored))
        {
            differences.Add($"table {tableName} is missing");
            return;
        }

        var storeObject = StoreObjectIdentifier.Table(table.Name, table.Schema);
        foreach (var column in table.Columns)
        {
            var name = $"column {tableName}.{column.Name}";
            if (!stored.TryGetValue(column.Name, out var found))
            {
                differences.Add($"{name} is missing");
                continue;
            }

            if (!StoreTypesMatch(column.StoreType, found.StoreType))
                differences.Add($"{name}: model {Normalize(column.StoreType)}, database {found.StoreType}");
            if (column.IsNullable != found.IsNullable)
                differences.Add(
                    $"{name}: model {Nullability(column.IsNullable)}, database {Nullability(found.IsNullable)}");
            var isIdentity =
                column.PropertyMappings.Any(
                    mapping => mapping.Property.GetValueGenerationStrategy(
                        storeObject) == SqlServerValueGenerationStrategy.IdentityColumn);
            if (isIdentity != found.IsIdentity)
                differences.Add($"{name}: model {Identity(isIdentity)}, database {Identity(found.IsIdentity)}");
        }

        var mapped = new HashSet<string>(table.Columns.Select(c => c.Name), Names);
        foreach (var extra in stored.Values.Where(c => !c.IsNullable && !c.IsGenerated && !mapped.Contains(c.Name)))
            differences.Add(
                $"column {tableName}.{extra.Name} is NOT NULL without a default and not in the model: inserts through "
                + "the model fail");

        schema.UniqueIndexes.TryGetValue(tableName, out var uniques);
        uniques ??= [];
        if (table.PrimaryKey is { } primaryKey)
        {
            var expected = Columns(primaryKey.Columns.Select(c => c.Name));
            var actual = uniques.FirstOrDefault(u => u.IsPrimaryKey)?.Columns ?? "none";
            if (!Names.Equals(expected, actual))
                differences.Add($"primary key of {tableName}: model {expected}, database {actual}");
        }

        var modelUniques = table.UniqueConstraints.Where(u => !u.GetIsPrimaryKey()).Select(
            u => u.Columns.Select(c => c.Name))
            .Concat(table.Indexes.Where(i => i.IsUnique).Select(i => i.Columns.Select(c => c.Name)))
            .Select(Columns).Distinct(Names);
        foreach (var unique in modelUniques.Where(u => !uniques.Any(stored => Names.Equals(stored.Columns, u))))
            differences.Add($"unique index of {tableName} {unique} is missing");
    }

    private static string Columns(IEnumerable<string> columns) => $"({string.Join(", ", columns)})";

    private static string Nullability(bool isNullable) => isNullable ? "NULL" : "NOT NULL";

    private static string Identity(bool isIdentity) => isIdentity ? "identity" : "not identity";

    private static string SequenceType(Type type) => type switch
    {
        _ when type == typeof(long) => "bigint",
        _ when type == typeof(int) => "int",
        _ when type == typeof(short) => "smallint",
        _ when type == typeof(byte) => "tinyint",
        _ when type == typeof(decimal) => "decimal",
        _ => type.Name,
    };

    /// <summary>
    /// A model type without arguments (<c>datetimeoffset</c>, <c>decimal</c>) accepts the database's default ones.
    /// </summary>
    private static bool StoreTypesMatch(string modelType, string databaseType)
    {
        var model = Normalize(modelType);
        return model.Contains('(', StringComparison.Ordinal)
            ? string.Equals(model, databaseType, StringComparison.OrdinalIgnoreCase)
            : string.Equals(model, BaseType(databaseType), StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalize(string storeType)
    {
        var type = storeType.Replace(" ", string.Empty, StringComparison.Ordinal);
        return string.Equals(type, "timestamp", StringComparison.OrdinalIgnoreCase) ? "rowversion" : type;
    }

    private static string BaseType(string storeType)
    {
        var parenthesis = storeType.IndexOf('(', StringComparison.Ordinal);
        return parenthesis < 0 ? storeType : storeType[..parenthesis];
    }

    private static async Task<DatabaseSchema> ReadSchemaAsync(DbContext context, CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();
        var isOpenedHere = connection.State != ConnectionState.Open;
        if (isOpenedHere)
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var schema = new DatabaseSchema();
            await ReadAsync(connection, ColumnsQuery, reader =>
            {
                var key = $"{reader.GetString(0)}.{reader.GetString(1)}";
                if (!schema.Columns.TryGetValue(key, out var table))
                    schema.Columns[key] = table = new Dictionary<string, DatabaseColumn>(Names);
                var column = DatabaseColumn.Read(reader);
                table[column.Name] = column;
            }, cancellationToken).ConfigureAwait(false);

            var indexes =
                new Dictionary<string, (string Table, bool IsPrimaryKey, List<string> Columns)>(StringComparer.Ordinal);
            await ReadAsync(connection, UniqueIndexesQuery, reader =>
            {
                var table = $"{reader.GetString(0)}.{reader.GetString(1)}";
                var key = $"{table}.{reader.GetString(2)}";
                if (!indexes.TryGetValue(key, out var index))
                    indexes[key] = index = (table, reader.GetInt32(3) == 1, []);
                index.Columns.Add(reader.GetString(4));
            }, cancellationToken).ConfigureAwait(false);
            foreach (var (table, isPrimaryKey, columns) in indexes.Values)
            {
                if (!schema.UniqueIndexes.TryGetValue(table, out var list))
                    schema.UniqueIndexes[table] = list = [];
                list.Add(new DatabaseUniqueIndex(isPrimaryKey, Columns(columns)));
            }

            await ReadAsync(connection, SequencesQuery, reader =>
                schema.Sequences[
                    $"{reader.GetString(0)}.{reader.GetString(1)}"] = $"{reader.GetString(2)} increment "
                        + $"{reader.GetInt64(3).ToString(CultureInfo.InvariantCulture)}",
                cancellationToken).ConfigureAwait(false);
            return schema;
        }
        finally
        {
            if (isOpenedHere)
                await connection.CloseAsync().ConfigureAwait(false);
        }
    }

    private static async Task ReadAsync(
        DbConnection connection,
        string query,
        Action<DbDataReader> read,
        CancellationToken cancellationToken)
    {
        var command = connection.CreateCommand();
        await using (command.ConfigureAwait(false))
        {
#pragma warning disable CA2100 // Constant queries without input.
            command.CommandText = query;
#pragma warning restore CA2100
            var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
            await using (reader.ConfigureAwait(false))
            {
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
                    read(reader);
            }
        }
    }

    private sealed class DatabaseSchema
    {
        public Dictionary<string, Dictionary<string, DatabaseColumn>> Columns { get; } = new(Names);

        public Dictionary<string, List<DatabaseUniqueIndex>> UniqueIndexes { get; } = new(Names);

        public Dictionary<string, string> Sequences { get; } = new(Names);
    }

    private sealed record DatabaseUniqueIndex(bool IsPrimaryKey, string Columns);

    private sealed record DatabaseColumn(
        string Name,
        string StoreType,
        bool IsNullable,
        bool IsGenerated,
        bool IsIdentity
    )
    {
        public static DatabaseColumn Read(DbDataReader reader)
        {
            var dataType = reader.GetString(3);
            var storeType = dataType switch
            {
                "timestamp" => "rowversion",
                "decimal" or "numeric" => $"{dataType}({Number(reader, 5)},{Number(reader, 6)})",
                _ when LengthTypes.Contains(dataType) => $"{dataType}({(Number(reader, 4) == -1
                    ? "max"
                    : Number(reader, 4).ToString(CultureInfo.InvariantCulture))})",
                _ when PrecisionTypes.Contains(dataType) => $"{dataType}({Number(reader, 7)})",
                _ => dataType,
            };
            return new DatabaseColumn(
                reader.GetString(2),
                storeType,
                reader.GetString(8) == "YES",
                reader.GetInt32(9) == 1,
                reader.GetInt32(10) == 1);
        }

        private static int Number(DbDataReader reader, int ordinal) =>
            Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
    }
}
