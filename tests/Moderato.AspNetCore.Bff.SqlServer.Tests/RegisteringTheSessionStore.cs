using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.SqlServer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.AspNetCore.Bff.SqlServer.Tests;

/// <summary>The SQL Server session store is the keyed cache of the BFF (ADR-0047).</summary>
public sealed class RegisteringTheSessionStore
{
    [Fact]
    public void The_keyed_session_cache_is_the_SQL_Server_cache()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "Server=.;Database=App;Trusted_Connection=True"
            });
        builder.AddModeratoBffSqlServerSessionStore("Default");
        using var app = builder.Build();

        var cache = app.Services.GetRequiredKeyedService<IDistributedCache>(BffDefaults.SessionStoreKey);

        Assert.IsType<SqlServerCache>(cache);
        Assert.Null(app.Services.GetService<IDistributedCache>());   // the app's own cache is untouched
    }

    [Fact]
    public void A_missing_connection_string_names_itself()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.AddModeratoBffSqlServerSessionStore("Sessions");
        using var app = builder.Build();

        var exception = Assert.Throws<InvalidOperationException>(
            () => app.Services.GetRequiredKeyedService<IDistributedCache>(BffDefaults.SessionStoreKey));

        Assert.Contains("ConnectionStrings:Sessions", exception.Message, StringComparison.Ordinal);
    }
}
