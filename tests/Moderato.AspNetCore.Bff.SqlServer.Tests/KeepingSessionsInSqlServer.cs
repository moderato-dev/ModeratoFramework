using System.Security.Cryptography;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Migrations;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Bff.SqlServer.Tests;

/// <summary>The migrated <c>bff.Sessions</c> is the table the SQL Server cache of .NET expects (ADR-0047).</summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class KeepingSessionsInSqlServer(
    SessionDatabase database
) : IClassFixture<SessionDatabase>
{
    private static readonly DistributedCacheEntryOptions Lifetime = new()
    {
        SlidingExpiration = TimeSpan.FromDays(30),
        AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(90),
    };

    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_stored_session_is_read_back()
    {
        await using var app = CreateApp();
        var sessions = SessionsOf(app);
        var session = RandomNumberGenerator.GetBytes(20_000);   // larger than a varbinary(8000)

        await sessions.SetAsync("bff:read", session, Lifetime, Cancellation);

        Assert.Equal(session, await sessions.GetAsync("bff:read", Cancellation));
    }

    [Fact]
    public async Task Storing_a_session_again_replaces_it()
    {
        await using var app = CreateApp();
        var sessions = SessionsOf(app);
        await sessions.SetAsync("bff:replaced", [1], Lifetime, Cancellation);

        await sessions.SetAsync("bff:replaced", [2], Lifetime, Cancellation);

        Assert.Equal([2], await sessions.GetAsync("bff:replaced", Cancellation));
    }

    [Fact]
    public async Task A_removed_session_is_gone()
    {
        await using var app = CreateApp();
        var sessions = SessionsOf(app);
        await sessions.SetAsync("bff:removed", [1], Lifetime, Cancellation);

        await sessions.RemoveAsync("bff:removed", Cancellation);

        Assert.Null(await sessions.GetAsync("bff:removed", Cancellation));
    }

    [Fact]
    public async Task Keys_that_differ_only_in_case_are_different_sessions()
    {
        await using var app = CreateApp();
        var sessions = SessionsOf(app);

        await sessions.SetAsync("bff:Case", [1], Lifetime, Cancellation);
        await sessions.SetAsync("bff:case", [2], Lifetime, Cancellation);

        Assert.Equal([1], await sessions.GetAsync("bff:Case", Cancellation));
    }

    private WebApplication CreateApp()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = database.Database.ConnectionString
            });
        builder.AddModeratoBffSqlServerSessionStore("Default");
        return builder.Build();
    }

    private static IDistributedCache SessionsOf(WebApplication app) =>
        app.Services.GetRequiredKeyedService<IDistributedCache>(BffDefaults.SessionStoreKey);
}

/// <summary>A collection fixture: the fast tests of this project run without SQL Server or Docker.</summary>
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}

/// <summary>A database migrated as the app's Migrator does it.</summary>
public sealed class SessionDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        BffSessionStoreMigrations.MigrateUp(connectionString);
        return Task.CompletedTask;
    }
}
