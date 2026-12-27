using System.Net;
using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modules.Audit.Contracts.Queries;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Audit.Tests;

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
    public void The_module_has_a_search_the_tree_of_one_action_and_the_choices_of_the_filters()
    {
        var endpoints = EndpointCatalog.Describe(_app.Services).Where(e => e.Module == AuditModule.ModuleName);

        Assert.Equal(
            [
                ("GetAuditAccess", HttpMethods.Get, "/api/moderato/audit/access", false),
                ("GetAuditScopeTree", HttpMethods.Get, "/api/moderato/audit/scopes/{scopeId:guid}/tree", false),
                ("SearchAuditRecords", HttpMethods.Query, "/api/moderato/audit/records", true),
                ("SearchAuditUnits", HttpMethods.Get, "/api/moderato/audit/units", false),
                ("SearchAuditUsers", HttpMethods.Get, "/api/moderato/audit/users", false),
            ],
            endpoints.Select(e => (e.Name, e.HttpMethod, e.Route, e.IsList)).OrderBy(e => e.Name));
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
        using var client = _app.CreateClient(TestTenants.Acme, "user-1", "notes.write");

        using var response = await client.QueryAsJsonAsync(AuditRecords, new AuditRecordsQuery(), Token);

        await response.AssertStatusAsync(HttpStatusCode.Forbidden);
    }
}
