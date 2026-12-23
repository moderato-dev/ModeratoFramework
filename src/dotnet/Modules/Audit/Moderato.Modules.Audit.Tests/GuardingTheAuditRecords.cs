using System.Net;
using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Audit.Contracts;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Audit.Tests;

/// <summary>Audit records are personal data: only callers with the read permission may search them.</summary>
public sealed class GuardingTheAuditRecords : IAsyncLifetime
{
    private static readonly Uri AuditRecords = new("/api/moderato/audit/records", UriKind.Relative);

    private AuditApp _app = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    // Nothing here reaches the database: authorization answers first.
    public async ValueTask InitializeAsync() =>
        _app = await AuditApp.StartAsync("Server=unused;Database=unused;Integrated Security=true");

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public void The_search_is_QUERY_audit_records_of_the_audit_module()
    {
        var endpoint = Assert.Single(EndpointCatalog.Describe(_app.Services), e => e.Module == AuditModule.ModuleName);

        Assert.Equal(
            ("SearchAuditRecords", HttpMethods.Query, "/api/moderato/audit/records", true),
            (endpoint.Name, endpoint.HttpMethod, endpoint.Route, endpoint.IsList));
    }

    [Fact]
    public async Task An_anonymous_caller_is_unauthorized()
    {
        using var client = _app.CreateAnonymousClient();

        using var response = await client.QueryAsJsonAsync(AuditRecords, new AuditRecordsQuery(), Token);

        await response.AssertStatusAsync(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_caller_without_the_read_permission_is_forbidden()
    {
        using var client = _app.CreateClient("acme", "user-1", "notes.write");

        using var response = await client.QueryAsJsonAsync(AuditRecords, new AuditRecordsQuery(), Token);

        await response.AssertStatusAsync(HttpStatusCode.Forbidden);
    }
}
