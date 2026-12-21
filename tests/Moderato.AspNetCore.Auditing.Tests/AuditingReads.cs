using Microsoft.AspNetCore.Builder;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;

namespace Moderato.AspNetCore.Auditing.Tests;

/// <summary>
/// Reads of sensitive data are audited only where the module's policy sets the entity to
/// <see cref="AuditLevel.Reads"/>.
/// </summary>
public sealed class AuditingReads
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Audits_a_read_when_the_entity_level_is_Reads()
    {
        await using var app = await TestApp.StartAsync(
            MapStatement,
            services => services.AddAuditPolicy(
                "banking",
                AuditLevel.Basic,
                banking => banking.Entity("statement", AuditLevel.Reads)));

        using var response = await app.Client.GetAsync(new Uri("/statements/7", UriKind.Relative), Token);

        var scope = Assert.Single(app.Scopes.Begun);
        Assert.Equal("audit.statements.viewed", scope.Key);
        Assert.Equal(new Dictionary<string, AuditValue> { ["statementId"] = 7L }, scope.Parameters);
    }

    [Theory]
    [InlineData(AuditLevel.Off)]
    [InlineData(AuditLevel.Basic)]
    [InlineData(AuditLevel.Full)]
    public async Task Skips_the_scope_below_Reads(AuditLevel level)
    {
        await using var app = await TestApp.StartAsync(
            MapStatement,
            services => services.AddAuditPolicy(
                "banking",
                AuditLevel.Basic,
                banking => banking.Entity("statement", level)));

        using var response = await app.Client.GetAsync(new Uri("/statements/7", UriKind.Relative), Token);

        Assert.Empty(app.Scopes.Begun);
        Assert.Equal("none", await response.Content.ReadAsStringAsync(Token));
    }

    private static void MapStatement(WebApplication app) =>
        app.MapGet(
            "/statements/{statementId:long}",
            (long statementId, IAuditContext audit) => audit.Current?.Key ?? "none")
            .AuditedRead(
                "audit.statements.viewed",
                "banking",
                "statement",
                (long statementId) => new() { ["statementId"] = statementId });
}
