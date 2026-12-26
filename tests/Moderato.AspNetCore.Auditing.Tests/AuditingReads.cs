using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.Text.Encodings.Web;
using Moderato.AspNetCore.ETags;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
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
            services => ReadsOf(services, new ReadRecorder()));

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

    [Fact]
    public async Task Stores_one_record_of_the_action_with_the_ids_shown_before_returning_the_list()
    {
        var recorder = new ReadRecorder();
        await using var app = await TestApp.StartAsync(MapStatements, services => ReadsOf(services, recorder));

        using var response = await app.Client.GetAsync(new Uri("/statements", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = Assert.Single(recorder.Stored);
        Assert.Equal(("statement", null, "audit.statements.listed", "3,5,8"), stored);
    }

    [Fact]
    public async Task Names_the_entity_id_when_exactly_one_was_shown()
    {
        var recorder = new ReadRecorder();
        await using var app = await TestApp.StartAsync(MapStatements, services => ReadsOf(services, recorder));

        using var response = await app.Client.GetAsync(new Uri("/statements/4", UriKind.Relative), Token);

        Assert.Equal(("statement", "4", "audit.statements.viewed", "4"), Assert.Single(recorder.Stored));
    }

    [Fact]
    public async Task Fails_the_read_and_returns_no_data_when_the_record_cannot_be_stored()
    {
        var recorder = new ReadRecorder { Failure = new InvalidOperationException("outbox down") };
        await using var app = await TestApp.StartAsync(MapStatements, services => ReadsOf(services, recorder));

        var failure = await Record.ExceptionAsync(async () =>
        {
            using var response = await app.Client.GetAsync(new Uri("/statements", UriKind.Relative), Token);
            Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
            Assert.DoesNotContain("balance", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
        });

        Assert.True(failure is null or InvalidOperationException { Message: "outbox down" });
        Assert.Empty(recorder.Stored);
    }

    [Fact]
    public async Task Finds_an_endpoint_that_returns_a_read_audited_entity_without_AuditedRead()
    {
        await using var app = await TestApp.StartAsync(
            MapStatements, services => ReadsOf(services, new ReadRecorder()));

        var offenders = AuditedReadConvention.FindUnaudited(
            app.Endpoints,
            app.Policy,
            new Dictionary<Type, (string, string)> { [typeof(StatementDto)] = ("banking", "statement") });

        Assert.Equal(["HTTP: GET /unaudited"], offenders);
    }

    [Theory]
    [InlineData("/problem", HttpStatusCode.NotFound)]
    [InlineData("/not-found", HttpStatusCode.NotFound)]
    [InlineData("/union/1", HttpStatusCode.NotFound)]
    [InlineData("/forbid", HttpStatusCode.Forbidden)]
    [InlineData("/union-forbid", HttpStatusCode.Forbidden)]
    [InlineData("/redirect", HttpStatusCode.Redirect)]
    public async Task Returns_an_error_result_as_it_is_and_stores_no_record(string path, HttpStatusCode expected)
    {
        var recorder = new ReadRecorder();
        await using var app = await TestApp.StartAsync(
            MapShowingResults,
            services =>
            {
                ReadsOf(services, recorder);
                services.AddAuthentication("test").AddScheme<AuthenticationSchemeOptions, NoUserHandler>("test", null);
            });

        using var response = await app.Client.GetAsync(new Uri(path, UriKind.Relative), Token);

        Assert.Equal(expected, response.StatusCode);
        Assert.Empty(recorder.Stored);
    }

    [Theory]
    [InlineData("GET", null, HttpStatusCode.OK, 1)]
    [InlineData("HEAD", null, HttpStatusCode.OK, 1)]
    [InlineData("GET", "\"4\"", HttpStatusCode.NotModified, 0)]
    public async Task Audits_a_read_returned_through_WithETag(
        string method,
        string? ifNoneMatch,
        HttpStatusCode expected,
        int records)
    {
        var recorder = new ReadRecorder();
        await using var app = await TestApp.StartAsync(
            web => web.MapGetAndHead(
                "/etag/{id:long}",
                (long id, HttpContext context) =>
                    TypedResults.Ok(new StatementDto(id, 1m)).WithETag(4, context))
                .AuditedReadShowing(
                    "audit.statements.viewed",
                    "banking",
                    "statement",
                    (StatementDto item) => [item.Id.ToString(CultureInfo.InvariantCulture)]),
            services => ReadsOf(services, recorder));
        using var request = new HttpRequestMessage(new HttpMethod(method), new Uri("/etag/9", UriKind.Relative));
        if (ifNoneMatch is not null)
            request.Headers.TryAddWithoutValidation("If-None-Match", ifNoneMatch);

        using var response = await app.Client.SendAsync(request, Token);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(records, recorder.Stored.Count);
    }

    [Fact]
    public async Task Lists_the_ids_shown_by_a_result_inside_a_Results_union()
    {
        var recorder = new ReadRecorder();
        await using var app = await TestApp.StartAsync(MapShowingResults, services => ReadsOf(services, recorder));

        using var response = await app.Client.GetAsync(new Uri("/union/9", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(("statement", "9", "audit.statements.viewed", "9"), Assert.Single(recorder.Stored));
    }

    [Fact]
    public async Task Finds_a_read_audited_entity_held_in_a_property_of_the_response()
    {
        await using var app = await TestApp.StartAsync(
            MapShowingResults, services => ReadsOf(services, new ReadRecorder()));

        var offenders = AuditedReadConvention.FindUnaudited(
            app.Endpoints,
            app.Policy,
            new Dictionary<Type, (string, string)> { [typeof(StatementDto)] = ("banking", "statement") });

        Assert.Equal(["HTTP: GET /page"], offenders);
    }

    private sealed class NoUserHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder
    ) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(AuthenticateResult.NoResult());
    }

    private sealed record StatementPage(IReadOnlyList<StatementDto> Items);

    private static void MapShowingResults(WebApplication app)
    {
        app.MapGet("/problem", () => TypedResults.Problem(statusCode: 404))
            .AuditedReadShowing("audit.statements.listed", "banking", "statement", (StatementDto[] _) => ["x"]);
        app.MapGet("/not-found", () => TypedResults.NotFound())
            .AuditedReadShowing("audit.statements.listed", "banking", "statement", (StatementDto[] _) => ["x"]);
        app.MapGet("/forbid", () => TypedResults.Forbid())
            .AuditedReadShowing("audit.statements.listed", "banking", "statement", (StatementDto[] _) => ["x"]);
        app.MapGet("/redirect", () => TypedResults.Redirect("/elsewhere"))
            .AuditedReadShowing("audit.statements.listed", "banking", "statement", (StatementDto[] _) => ["x"]);
        app.MapGet(
            "/union-forbid",
            Results<Ok<StatementDto>, ForbidHttpResult> () => TypedResults.Forbid())
            .AuditedReadShowing(
                "audit.statements.viewed",
                "banking",
                "statement",
                (StatementDto item) => [item.Id.ToString(CultureInfo.InvariantCulture)]);
        app.MapGet(
            "/union/{id:long}",
            Results<Ok<StatementDto>, NotFound> (long id) =>
                id == 9 ? TypedResults.Ok(new StatementDto(id, 1m)) : TypedResults.NotFound())
            .AuditedReadShowing(
                "audit.statements.viewed",
                "banking",
                "statement",
                (StatementDto item) => [item.Id.ToString(CultureInfo.InvariantCulture)]);
        app.MapGet("/page", () => TypedResults.Ok(new StatementPage([new(1, 1m)])))
            .Produces<StatementPage>();
    }

    private static void ReadsOf(IServiceCollection services, ReadRecorder recorder)
    {
        services.AddAuditPolicy("banking", AuditLevel.Basic, banking => banking.Entity("statement", AuditLevel.Reads));
        services.AddKeyedSingleton<IAuditRecorder>(
            "banking",
            (provider, _) => recorder.Using(provider.GetRequiredService<IAuditContext>()));
    }

    private sealed record StatementDto(long Id, decimal Balance);

    private static void MapStatements(WebApplication app)
    {
        StatementDto[] all = [new(3, 10m), new(5, 20m), new(8, 30m)];
        app.MapGet("/statements", () => TypedResults.Ok(all))
            .AuditedReadShowing(
                "audit.statements.listed",
                "banking",
                "statement",
                (StatementDto[] items) => items.Select(item => item.Id.ToString(CultureInfo.InvariantCulture)));
        app.MapGet("/statements/{id:long}", (long id) => TypedResults.Ok(new StatementDto(id, 1m)))
            .AuditedRead(
                "audit.statements.viewed",
                "banking",
                "statement",
                (long id) => new() { ["statementId"] = id },
                (StatementDto item) => [item.Id.ToString(CultureInfo.InvariantCulture)]);
        app.MapGet("/unaudited", () => TypedResults.Ok(all));
    }

    private sealed class ReadRecorder : IAuditRecorder
    {
        private IAuditContext? _context;

        public Exception? Failure { get; init; }

        public ReadRecorder Using(IAuditContext context)
        {
            _context = context;
            return this;
        }

        public List<(string Entity, string? Id, string ScopeKey, string? Shown)> Stored { get; } = [];

        public void Record(
            string key,
            IReadOnlyDictionary<string, AuditValue>? parameters = null,
            AuditCategory category = AuditCategory.Custom,
            AuditSubject? subject = null) => throw new NotSupportedException();

        public Task RecordAndSaveAsync(
            string key,
            IReadOnlyDictionary<string, AuditValue>? parameters = null,
            AuditCategory category = AuditCategory.Custom,
            AuditSubject? subject = null,
            CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public Task RecordCurrentScopeAndSaveAsync(
            string entityType,
            string? entityId = null,
            CancellationToken cancellationToken = default)
        {
            if (Failure is { } failure)
                throw failure;

            var scope = _context!.Current!;
            Stored.Add((
                entityType,
                entityId,
                scope.Key,
                scope.Extensions.TryGetValue(AuditedEndpointConventionBuilderExtensions.ShownIds, out var shown)
                    ? (string)shown.Value
                    : null));
            return Task.CompletedTask;
        }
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
