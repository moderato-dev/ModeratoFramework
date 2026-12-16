using System.Data;
using System.Data.Common;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Moderato.Testing.Integration;

/// <summary>
/// The schema-vs-model test (ADR-0005): the migrations own the schema and the DbContext only maps it, so drift shows here
/// instead of in the first query that touches it. Run it once per DbContext, after the Migrator's code migrated the test
/// database. SQL Server.
/// </summary>
public static class SchemaAssert
{
    private const string ColumnsQuery = """
        SELECT c.TABLE_SCHEMA, c.TABLE_NAME, c.COLUMN_NAME, c.DATA_TYPE, c.CHARACTER_MAXIMUM_LENGTH, c.NUMERIC_PRECISION,
            c.NUMERIC_SCALE, c.DATETIME_PRECISION, c.IS_NULLABLE,
            CASE WHEN c.COLUMN_DEFAULT IS NOT NULL OR c.DATA_TYPE = 'timestamp'
                OR COLUMNPROPERTY(OBJECT_ID(QUOTENAME(c.TABLE_SCHEMA) + '.' + QUOTENAME(c.TABLE_NAME)), c.COLUMN_NAME, 'IsIdentity') = 1
                OR COLUMNPROPERTY(OBJECT_ID(QUOTENAME(c.TABLE_SCHEMA) + '.' + QUOTENAME(c.TABLE_NAME)), c.COLUMN_NAME, 'IsComputed') = 1
                THEN 1 ELSE 0 END
        FROM INFORMATION_SCHEMA.COLUMNS c
        JOIN INFORMATION_SCHEMA.TABLES t ON t.TABLE_SCHEMA = c.TABLE_SCHEMA AND t.TABLE_NAME = c.TABLE_NAME AND t.TABLE_TYPE = 'BASE TABLE'
        """;

    private const string SequencesQuery = "SELECT SEQUENCE_SCHEMA, SEQUENCE_NAME FROM INFORMATION_SCHEMA.SEQUENCES";

    private static readonly HashSet<string> LengthTypes = new(StringComparer.Ordinal) { "char", "varchar", "nchar", "nvarchar", "binary", "varbinary" };

    private static readonly HashSet<string> PrecisionTypes = new(StringComparer.Ordinal) { "datetime2", "datetimeoffset", "time" };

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
    /// Fails unless every table, column and sequence the model of <paramref name="context"/> maps exists in its database as
    /// mapped (store type, nullability), and every NOT NULL column the model does not map has a default (identity, computed,
    /// rowversion or a default constraint), so inserts through the model work. Unmapped tables (<c>VersionInfo</c>) and
    /// unmapped nullable columns (an expand step ahead of the code) pass. The failure lists every difference.
    /// </summary>
    /// <param name="context">The DbContext, connected to the migrated database.</param>
    /// <returns>A task that completes when the schema was compared.</returns>
    public static async Task MatchesModelAsync(DbContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var model = context.Model;
        var defaultSchema = model.GetDefaultSchema() ?? "dbo";
        var (columns, sequences) = await ReadSchemaAsync(context, TestContext.Current.CancellationToken).ConfigureAwait(false);

        var differences = new List<string>();
        foreach (var table in model.GetRelationalModel().Tables.OrderBy(t => t.Schema).ThenBy(t => t.Name))
            CompareTable(table, table.Schema ?? defaultSchema, columns, differences);

        foreach (var sequence in model.GetSequences())
        {
            var schema = sequence.Schema ?? defaultSchema;
            if (!sequences.Contains((schema, sequence.Name))) differences.Add($"sequence {schema}.{sequence.Name} is missing");
        }

        if (differences.Count > 0)
        {
            Assert.Fail($"The database schema does not match the EF Core model of {context.GetType().Name}:{Environment.NewLine}- "
                + string.Join($"{Environment.NewLine}- ", differences));
        }
    }

    private static void CompareTable(ITable table, string schema, Dictionary<(string Schema, string Table), Dictionary<string, DatabaseColumn>> columns, List<string> differences)
    {
        if (!columns.TryGetValue((schema, table.Name), out var stored))
        {
            differences.Add($"table {schema}.{table.Name} is missing");
            return;
        }

        foreach (var column in table.Columns)
        {
            var name = $"column {schema}.{table.Name}.{column.Name}";
            if (!stored.TryGetValue(column.Name, out var found))
            {
                differences.Add($"{name} is missing");
                continue;
            }

            if (!StoreTypesMatch(column.StoreType, found.StoreType))
                differences.Add($"{name}: model {Normalize(column.StoreType)}, database {found.StoreType}");
            if (column.IsNullable != found.IsNullable)
                differences.Add($"{name}: model {Nullability(column.IsNullable)}, database {Nullability(found.IsNullable)}");
        }

        foreach (var extra in stored.Values.Where(c => !c.IsNullable && !c.IsGenerated && table.FindColumn(c.Name) is null))
            differences.Add($"column {schema}.{table.Name}.{extra.Name} is NOT NULL without a default and not in the model: inserts through the model fail");
    }

    private static string Nullability(bool isNullable) => isNullable ? "NULL" : "NOT NULL";

    /// <summary>A model type without arguments (<c>datetimeoffset</c>, <c>decimal</c>) accepts the database's default ones.</summary>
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

    private static async Task<(Dictionary<(string Schema, string Table), Dictionary<string, DatabaseColumn>> Columns, HashSet<(string Schema, string Name)> Sequences)> ReadSchemaAsync(
        DbContext context, CancellationToken cancellationToken)
    {
        var connection = context.Database.GetDbConnection();
        var isOpenedHere = connection.State != ConnectionState.Open;
        if (isOpenedHere) await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var columns = new Dictionary<(string, string), Dictionary<string, DatabaseColumn>>();
            await ReadAsync(connection, ColumnsQuery, reader =>
            {
                var key = (reader.GetString(0), reader.GetString(1));
                if (!columns.TryGetValue(key, out var table)) columns[key] = table = new Dictionary<string, DatabaseColumn>(StringComparer.Ordinal);
                var column = DatabaseColumn.Read(reader);
                table[column.Name] = column;
            }, cancellationToken).ConfigureAwait(false);

            var sequences = new HashSet<(string, string)>();
            await ReadAsync(connection, SequencesQuery, reader => sequences.Add((reader.GetString(0), reader.GetString(1))), cancellationToken).ConfigureAwait(false);
            return (columns, sequences);
        }
        finally
        {
            if (isOpenedHere) await connection.CloseAsync().ConfigureAwait(false);
        }
    }

    private static async Task ReadAsync(DbConnection connection, string query, Action<DbDataReader> read, CancellationToken cancellationToken)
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
                while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false)) read(reader);
            }
        }
    }

    private sealed record DatabaseColumn(string Name, string StoreType, bool IsNullable, bool IsGenerated)
    {
        public static DatabaseColumn Read(DbDataReader reader)
        {
            var dataType = reader.GetString(3);
            var storeType = dataType switch
            {
                "timestamp" => "rowversion",
                "decimal" or "numeric" => $"{dataType}({Number(reader, 5)},{Number(reader, 6)})",
                _ when LengthTypes.Contains(dataType) => $"{dataType}({(Number(reader, 4) == -1 ? "max" : Number(reader, 4).ToString(CultureInfo.InvariantCulture))})",
                _ when PrecisionTypes.Contains(dataType) => $"{dataType}({Number(reader, 7)})",
                _ => dataType,
            };
            return new DatabaseColumn(reader.GetString(2), storeType, reader.GetString(8) == "YES", reader.GetInt32(9) == 1);
        }

        private static int Number(DbDataReader reader, int ordinal) => Convert.ToInt32(reader.GetValue(ordinal), CultureInfo.InvariantCulture);
    }
}
