using System.Net;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.Messaging;
using Moderato.Modules.Audit.Contracts.Queries;
using Moderato.Modules.Audit.Contracts.Responses;
using Moderato.Modules.Audit.Contracts;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Audit.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ReadingByCategory(
    AuditDatabase database
) : IClassFixture<AuditDatabase>
{
    private static readonly Uri AuditRecords = new("/api/moderato/audit/records", UriKind.Relative);
    private static readonly Uri PlatformEvents = new("/api/moderato/audit/security-events/platform", UriKind.Relative);
    private static readonly Uri OwnEvents = new("/api/moderato/audit/security-events/own", UriKind.Relative);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("notes.audit.read-changes", "notes change", "notes custom")]
    [InlineData("notes.audit.read-views", "notes read")]
    [InlineData("invoices.audit.read-changes", "invoices change")]
    [InlineData(AuditPermissions.SecurityRead, "identity security")]
    public async Task A_right_shows_only_the_records_of_its_module_and_category(string right, params string[] visible)
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        var scope = await StoreOneOfEachAsync(app);

        var page = await SearchAsync(app, AuditRecords, new AuditRecordsQuery { ScopeId = scope }, "auditor-1", right);

        Assert.Equal(visible, page.Items.Select(r => $"{r.Module} {r.Category}").Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task Searches_one_category()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        var scope = await StoreOneOfEachAsync(app);

        var page = await SearchAsync(
            app,
            AuditRecords,
            new AuditRecordsQuery { ScopeId = scope, Category = "read" },
            "auditor-1",
            AuditApp.ReadChanges,
            AuditApp.ReadViews);

        Assert.Equal("read", Assert.Single(page.Items).Category);
    }

    [Fact]
    public async Task Without_any_right_the_answer_is_403()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient(TestTenants.Acme, "auditor-1", "notes.notes.read");

        using var response = await client.QueryAsJsonAsync(AuditRecords, new AuditRecordsQuery(), Token);

        await response.AssertProblemAsync(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task A_tenant_administrator_never_sees_the_security_events_of_another_tenant_or_of_none()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        var scope = NewScope(app);
        await StoreAsync(app, Records.SignIn(app.Time, "user-1", TestTenants.Acme, scope));
        await StoreAsync(app, Records.SignIn(app.Time, "user-2", TestTenants.Globex, scope));
        await StoreAsync(app, Records.SignIn(app.Time, null, null, scope));

        var page = await SearchAsync(
            app,
            AuditRecords,
            new AuditRecordsQuery { ScopeId = scope },
            "admin-1",
            AuditPermissions.SecurityRead);

        Assert.Equal(["user-1"], page.Items.Select(r => r.EntityId));
    }

    [Fact]
    public async Task The_platform_and_own_views_do_not_exist_until_the_app_adds_them()
    {
        await using var app = await AuditApp.StartAsync(database.ConnectionString);
        using var client = app.CreateClient(TestTenants.Acme, "user-1", AuditPermissions.PlatformSecurityRead);

        using var platform = await client.QueryAsJsonAsync(PlatformEvents, new AuditRecordsQuery(), Token);
        using var own = await client.QueryAsJsonAsync(OwnEvents, new AuditRecordsQuery(), Token);

        Assert.Equal((HttpStatusCode.NotFound, HttpStatusCode.NotFound), (platform.StatusCode, own.StatusCode));
    }

    [Fact]
    public async Task The_platform_view_shows_the_security_events_of_every_tenant_and_nothing_else()
    {
        await using var app = await AuditApp.StartAsync(
            database.ConnectionString,
            configureAudit: audit => audit.WithPlatformSecurityEvents());
        var scope = await StoreOneOfEachAsync(app);
        await StoreAsync(app, Records.SignIn(app.Time, "user-2", TestTenants.Globex, scope));
        await StoreAsync(app, Records.SignIn(app.Time, null, null, scope));
        var query = new AuditRecordsQuery { ScopeId = scope };

        var page = await SearchAsync(app, PlatformEvents, query, "operator-1", AuditPermissions.PlatformSecurityRead);

        Assert.All(page.Items, item => Assert.Equal("security", item.Category));
        Assert.Equal(
            [null, Guid.Parse(TestTenants.Globex), Guid.Parse(TestTenants.Acme)],
            page.Items.Select(r => r.TenantId));
    }

    [Fact]
    public async Task The_platform_view_needs_its_right_and_a_user_without_a_tenant()
    {
        await using var app = await AuditApp.StartAsync(
            database.ConnectionString,
            configureAudit: audit => audit.WithPlatformSecurityEvents());
        var query = new AuditRecordsQuery();
        using var operatorWithoutRight = app.CreateClient(null, "operator-1", AuditPermissions.SecurityRead);
        using var acmeAdmin = app.CreateClient(TestTenants.Acme, "admin-1", AuditPermissions.PlatformSecurityRead);
        using var globexAdmin = app.CreateClient(TestTenants.Globex, "admin-2", AuditPermissions.PlatformSecurityRead);

        using var noRight = await operatorWithoutRight.QueryAsJsonAsync(PlatformEvents, query, Token);
        using var acme = await acmeAdmin.QueryAsJsonAsync(PlatformEvents, query, Token);
        using var globex = await globexAdmin.QueryAsJsonAsync(PlatformEvents, query, Token);

        await noRight.AssertProblemAsync(HttpStatusCode.Forbidden);
        await acme.AssertProblemAsync(HttpStatusCode.Forbidden, TenancyProblemCodes.PlatformUserRequired);
        await globex.AssertProblemAsync(HttpStatusCode.Forbidden, TenancyProblemCodes.PlatformUserRequired);
    }

    [Fact]
    public async Task The_own_view_shows_a_user_the_events_of_the_own_account_and_never_of_someone_else()
    {
        await using var app = await AuditApp.StartAsync(
            database.ConnectionString,
            configureAudit: audit => audit.WithOwnSecurityEvents());
        var scope = NewScope(app);
        await StoreAsync(app, Records.SignIn(app.Time, "user-1", TestTenants.Acme, scope));
        await StoreAsync(app, Records.SignIn(app.Time, "user-2", TestTenants.Acme, scope));
        await StoreAsync(app, Records.SignIn(app.Time, null, TestTenants.Acme, scope));
        // user-1 changed the account of user-2: an event of user-2
        await StoreAsync(app, Records.SignIn(app.Time, "user-2", TestTenants.Acme, scope) with { UserId = "user-1" });

        var own = await SearchAsync(app, OwnEvents, new AuditRecordsQuery { ScopeId = scope }, "user-1");
        var someoneElse = await SearchAsync(
            app,
            OwnEvents,
            new AuditRecordsQuery { ScopeId = scope, EntityType = "user", EntityId = "user-2" },
            "user-1");
        using var anonymous = app.CreateAnonymousClient();
        using var refused = await anonymous.QueryAsJsonAsync(OwnEvents, new AuditRecordsQuery(), Token);

        Assert.Equal(["user-1"], own.Items.Select(r => r.EntityId));
        Assert.Empty(someoneElse.Items);
        await refused.AssertProblemAsync(HttpStatusCode.Unauthorized);
    }

    private static async Task<Guid> StoreOneOfEachAsync(AuditApp app)
    {
        var scope = NewScope(app);
        await StoreAsync(app, Records.Note(app.Time, scopeId: scope));
        await StoreAsync(app, Records.Note(app.Time, scopeId: scope, action: "read"));
        await StoreAsync(app, Records.Note(app.Time, scopeId: scope, action: "recorded", category: "custom"));
        await StoreAsync(app, Records.Note(app.Time, scopeId: scope, module: "invoices"));
        await StoreAsync(app, Records.SignIn(app.Time, "user-1", scopeId: scope));
        return scope;
    }

    private static Guid NewScope(AuditApp app) => Guid.CreateVersion7(app.Time.GetUtcNow());

    private static async Task StoreAsync(AuditApp app, AuditRecordedIntegrationEvent record)
    {
        var delivered = await app.DeliverAsync(record, record.TenantId?.ToString(), publisher: record.Module);
        Assert.Equal(DeliveryStatus.Handled, delivered.Status);
    }

    private static async Task<PagedResult<AuditRecordItem>> SearchAsync(
        AuditApp app,
        Uri view,
        AuditRecordsQuery query,
        string userId,
        params string[] permissions)
    {
        using var client = app.CreateClient(view == PlatformEvents ? null : TestTenants.Acme, userId, permissions);
        using var response = await client.QueryAsJsonAsync(view, query, Token);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return await response.ReadPageAsync<AuditRecordItem>(Token);
    }
}
