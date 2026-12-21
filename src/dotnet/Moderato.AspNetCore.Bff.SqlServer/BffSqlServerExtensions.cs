using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.SqlServer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Bff.SqlServer;

/// <summary>Keeps the BFF sessions in SQL Server (ADR-0047).</summary>
public static class BffSqlServerExtensions
{
    /// <summary>
    /// The schema of the session table; <c>BffSessionStoreMigrations</c> of <c>Moderato.Migrations</c> creates it.
    /// </summary>
    public const string Schema = "bff";

    /// <summary>The session table.</summary>
    public const string Table = "Sessions";

    /// <summary>
    /// Registers Microsoft's SQL Server cache (<c>bff.Sessions</c>) as the keyed <see cref="IDistributedCache"/>
    /// (<see cref="BffDefaults.SessionStoreKey"/>) that <c>AddModeratoBff()</c> keeps the sessions in; the app's own
    /// caches stay apart.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="connectionStringName">The name under <c>ConnectionStrings</c> (for example <c>Default</c>).</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddModeratoBffSqlServerSessionStore(
        this IHostApplicationBuilder builder,
        string connectionStringName)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionStringName);
        var configuration = builder.Configuration;
        builder.Services.AddKeyedSingleton<IDistributedCache>(
            BffDefaults.SessionStoreKey,
            (_, _) => new SqlServerCache(Options.Create(new SqlServerCacheOptions
            {
                ConnectionString = configuration.GetConnectionString(connectionStringName)
                    ?? throw new InvalidOperationException(
                        $"ConnectionStrings:{connectionStringName} is missing: the BFF session store needs it."),
                SchemaName = Schema,
                TableName = Table,
            })));
        return builder;
    }
}
