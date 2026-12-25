using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.Primitives;
using Moderato.Context;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.Modularity;
using Moderato.Modules.Audit.Infrastructure;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Audit.Tests.Fixtures;

public sealed class AuditApp : IAsyncDisposable
{
    public const string AuditedSubscription = "audit.notes.audit-recorded.v1";

    public const string TokenClaimsHeader = "Test-Token-Claims";

    public const string ReadChanges = "notes.audit.read-changes";

    public const string ReadViews = "notes.audit.read-views";

    public const string UnitHeader = "Test-Unit";

    private readonly WebApplication _app;

    private AuditApp(WebApplication app, FakeTimeProvider time)
    {
        _app = app;
        Time = time;
    }

    public FakeTimeProvider Time { get; }

    public IServiceProvider Services => _app.Services;

    // isDeliveredTwice: a relay that crashed after sending, before marking.
    public static async Task<AuditApp> StartAsync(
        string connectionString,
        bool isDeliveredTwice = false,
        Action<AuditModuleBuilder>? configureAudit = null,
        Action<IServiceCollection>? configureServices = null)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration[$"ConnectionStrings:{NotesModule.ConnectionStringName}"] = connectionString;
        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<ITenantCatalog>(new TenantCatalog());
        builder.Services.AddModeratoCurrentUser();
        builder.Services.Configure<WorkOriginOptions>(origin => origin.SessionIdClaimType = "sid");
        builder.Services.AddModeratoTenantResolution(tenants => tenants.UseClaim());
        builder.Services.AddModeratoEndpoints();
        builder.AddModule<NotesModule>();
        builder.AddAuditModule(audit =>
        {
            audit.AuditedModules(NotesModule.ModuleName, "invoices", "identity").UseSqlServer(connectionString);
            configureAudit?.Invoke(audit);
        });
        builder.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));
        if (isDeliveredTwice)
            DeliverTwice(builder.Services);

        configureServices?.Invoke(builder.Services);
        var app = builder.Build();
        app.UseModeratoProblemDetails();
        app.UseAuthentication();
        app.Use(AddTokenClaims);
        app.UseModeratoCurrentUser();
        app.Use(SetUnit);
        app.UseModeratoTenantResolution();
        app.UseAuthorization();
        app.MapModules();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return new AuditApp(app, time);
    }

    public HttpClient CreateClient(string? tenantId, string userId = "auditor-1", params string[] permissions)
    {
        var client = _app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.UserId, userId);
        if (tenantId is not null)
            client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.TenantId, tenantId);
        if (permissions.Length > 0)
            client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.Permissions, string.Join(',', permissions));
        return client;
    }

    public HttpClient CreateAnonymousClient() => _app.GetTestClient();

    public HttpClient CreateAuditor(string tenantId) =>
        CreateClient(tenantId, "auditor-1", ReadChanges, ReadViews);

    public async Task<long> WriteNoteAsync(string tenantId, string userId, string text)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenantId, null));
        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(userId);
        var db = scope.ServiceProvider.GetRequiredService<NotesDbContext>();
        var note = new NoteRow { Text = text };
        db.Notes.Add(note);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        return note.Id;
    }

    public Task RelayAsync() =>
        _app.Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(TestContext.Current.CancellationToken);

    public Task<DeliveryResult> DeliverAsync(
        AuditRecordedIntegrationEvent record,
        string? tenantId,
        Guid? messageId = null,
        string publisher = NotesModule.ModuleName) =>
        _app.Services.GetRequiredService<IMessagePump>().DeliverAsync(
            $"audit.{AuditRecordedIntegrationEvent.MessageTypeOf(publisher)}",
            new MessageEnvelope
            {
                MessageId = messageId ?? Guid.CreateVersion7(Time.GetUtcNow()),
                Type = AuditRecordedIntegrationEvent.MessageTypeOf(publisher),
                Source = publisher,
                OccurredAt = record.OccurredAt,
                Body = JsonSerializer.SerializeToUtf8Bytes(record, JsonSerializerOptions.Web),
                Headers = tenantId is null
                    ? new Dictionary<string, string>()
                    : new Dictionary<string, string> { [ContextHeaders.TenantId] = tenantId },
                PartitionKey = $"{record.EntityType}:{record.EntityId}",
            },
            deliveryCount: 1,
            TestContext.Current.CancellationToken);

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    // "client_id=assistant,acting_for=user-7": claims of a token, which the test sign-in does not issue.
    private static Task AddTokenClaims(HttpContext context, RequestDelegate next)
    {
        if (context.Request.Headers[TokenClaimsHeader].ToString() is { Length: > 0 } claims)
        {
            ((ClaimsIdentity)context.User.Identity!).AddClaims(
                claims.Split(',').Select(claim => claim.Split('=')).Select(claim => new Claim(claim[0], claim[1])));
        }

        return next(context);
    }

    // Stands in for the unit resolution of Moderato.AspNetCore.Units.
    private static Task SetUnit(HttpContext context, RequestDelegate next)
    {
        if (Guid.TryParse(context.Request.Headers[UnitHeader], out var unitId))
        {
            var origin = context.RequestServices.GetRequiredService<CurrentOriginAccessor>();
            origin.Set(origin.Origin with { UnitId = unitId });
        }

        return next(context);
    }

    private static void DeliverTwice(IServiceCollection services)
    {
        var transport = services.Single(d => d.ServiceType == typeof(IMessageTransport));
        services.Remove(transport);
        services.AddSingleton<IMessageTransport>(
            provider => new SentTwiceTransport((IMessageTransport)transport.ImplementationFactory!(provider)));
    }

    private sealed class SentTwiceTransport(
        IMessageTransport inner
    ) : IMessageTransport
    {
        public async Task<IReadOnlyList<SendFailure>> SendAsync(
            IReadOnlyList<MessageEnvelope> batch,
            CancellationToken cancellationToken)
        {
            _ = await inner.SendAsync(batch, cancellationToken);
            return await inner.SendAsync(batch, cancellationToken);
        }
    }

    private sealed class TenantCatalog : ITenantCatalog
    {
        private static readonly TenantInfo[] Tenants = [
            new(TenantId.Parse(TestTenants.Acme, null), TenantSlug.From("acme"), "Acme"),
            new(TenantId.Parse(TestTenants.Globex, null), TenantSlug.From("globex"), "Globex")
        ];

        public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TenantInfo>>(Tenants);

        public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(Tenants.FirstOrDefault(tenant => tenant.Id == tenantId));
    }
}
