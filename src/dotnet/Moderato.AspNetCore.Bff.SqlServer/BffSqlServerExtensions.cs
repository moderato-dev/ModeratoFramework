using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.SqlServer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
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

    /// <summary>Registers Microsoft's SQL Server cache (<c>bff.Sessions</c>) as the keyed
    /// <see cref="IDistributedCache"/> (<see cref="BffDefaults.SessionStoreKey"/>) that <c>AddModeratoBff()</c> keeps
    /// the sessions in; users no module keeps are listed in <c>bff.UserSessions</c>.</summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="connectionStringName">The name under <c>ConnectionStrings</c> (for example <c>Default</c>).</param>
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
                ConnectionString = ConnectionString(),
                SchemaName = Schema,
                TableName = Table,
            })));
        builder.Services.TryAddSingleton(TimeProvider.System);
        var userSessions = ServiceDescriptor.Singleton<IUserSessions, SqlUserSessions>(
            provider => new SqlUserSessions(ConnectionString(), provider.GetRequiredService<TimeProvider>()));
        builder.Services.TryAddEnumerable(userSessions);
        // It keeps every user and the first one is asked last: a module added earlier still keeps its own users.
        if (builder.Services.Remove(userSessions))
            builder.Services.Insert(0, userSessions);
        return builder;

        string ConnectionString() => configuration.GetConnectionString(connectionStringName)
            ?? throw new InvalidOperationException(
                $"ConnectionStrings:{connectionStringName} is missing: the BFF session store needs it.");
    }
}
