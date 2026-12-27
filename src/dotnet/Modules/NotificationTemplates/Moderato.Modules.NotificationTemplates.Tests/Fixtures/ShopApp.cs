using Moderato.Modules.NotificationTemplates.Infrastructure.Database;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.OpenApi;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Jobs;
using Moderato.Jobs.InMemory;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.Modules.Audit;
using Moderato.Modules.NotificationTemplates.Domain;
using Moderato.Modules.NotificationTemplates.Infrastructure;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.MultiTenancy.Primitives;
using Moderato.Notifications;
using Moderato.Testing.Integration;

namespace Moderato.Modules.NotificationTemplates.Tests.Fixtures;

public sealed class ShopApp : IAsyncDisposable
{
    public const string Admin = "0193f000-0000-7000-8000-000000000042";

    public static readonly TenantId Acme = new(new Guid("0193f000-0000-7000-8000-0000000000a1"));
    public static readonly TenantId Other = new(new Guid("0193f000-0000-7000-8000-0000000000a2"));

    private readonly WebApplication _app;

    private ShopApp(WebApplication app) => _app = app;

    public IServiceProvider Services => _app.Services;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<ShopApp> StartAsync(
        string connectionString,
        Action<NotificationTemplatesModuleBuilder>? configure = null,
        bool hasTenants = true)
    {
        var app = Build(connectionString, configure, hasTenants);
        await app.StartAsync(Token);
        return new ShopApp(app);
    }

    private static WebApplication Build(
        string connectionString,
        Action<NotificationTemplatesModuleBuilder>? configure,
        bool hasTenants)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["Moderato:MultiTenancy:Tenants:0:Id"] = Acme.ToString(),
            ["Moderato:MultiTenancy:Tenants:0:Slug"] = "acme",
            ["Moderato:MultiTenancy:Tenants:0:Name"] = "Acme",
            ["Moderato:MultiTenancy:Tenants:1:Id"] = Other.ToString(),
            ["Moderato:MultiTenancy:Tenants:1:Slug"] = "other",
            ["Moderato:MultiTenancy:Tenants:1:Name"] = "Other",
        });
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoETags();
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.AddAuthorization();
        builder.Services.AddModeratoCurrentUser();
        if (hasTenants)
            builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddOpenApi("v1", options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "Moderato.Modules.NotificationTemplates";
            return Task.CompletedTask;
        }));
        builder.Services.AddModeratoOpenApi();
        builder.Services.AddModeratoLocalization(
            localization => localization.AddFrameworkResources(typeof(ShopApp).Assembly));
        builder.Services.AddModeratoNotifications();
        builder.Services.AddSingleton<INotificationTranslator, ShopTranslator>();
        builder.Services.AddNotificationType<TicketAssigned>();
        builder.Services.AddNotificationType<Invoice>();
        builder.Services.AddNotificationType<SecurityNotice>();
        builder.AddNotificationTemplatesModule(texts =>
        {
            texts.UseSqlServerConnectionString("NotificationTemplates", fallbackName: "Default")
                .UseLanguages("en", "nl");
            (configure ?? Choices)(texts);
        });
        // The document of the frontend holds this module only.
        if (connectionString.Length > 0)
        {
            builder.AddAuditModule(
                audit => audit.AuditedModules(NotificationTemplatesModule.ModuleName).UseSqlServer(connectionString));
        }

        builder.AddModeratoJobs(jobs => jobs.UseInMemory());
        builder.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));

        var app = builder.Build();
        app.UseModeratoProblemDetails();
        app.UseAuthentication();
        app.UseModeratoCurrentUser();
        if (hasTenants)
            app.UseModeratoTenantResolution();
        app.UseAuthorization();
        app.MapModules();
        return app;
    }

    // Without a database: only what the document of the API needs.
    public static WebApplication BuildForDocument() =>
        Build("", configure: null, hasTenants: true);

    private static void Choices(NotificationTemplatesModuleBuilder texts) => texts
        .EditableBy<TicketAssigned>(TemplateTextEditors.PlatformAndTenantAdmin)
        .EditableBy<Invoice>(TemplateTextEditors.PlatformAdmin)
        .OthersEditableBy(TemplateTextEditors.None);

    public TemplateAdmin PlatformAdmin(params string[] permissions) => AdminOf(tenantId: null, "/platform/texts",
        permissions.Length > 0 ? permissions : [NotificationTemplatesPermissions.ManagePlatform]);

    public TemplateAdmin TenantAdmin(TenantId tenantId) =>
        AdminOf(tenantId, "/texts", [NotificationTemplatesPermissions.ManageTenant]);

    private TemplateAdmin AdminOf(TenantId? tenantId, string path, string[] permissions)
    {
        var client = _app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.UserId, Admin);
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.Permissions, string.Join(',', permissions));
        if (tenantId is { } id)
            client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.TenantId, id.ToString());
        return new TemplateAdmin(client, path);
    }

    // What the dispatcher asks when it sends a notification.
    public async Task<NotificationTextOverride?> TextInUseAsync(
        string typeKey,
        string channel,
        string language,
        TenantId? tenantId)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INotificationTextSource>()
            .FindAsync(typeKey, channel, language, tenantId?.Value, Token);
    }

    public Task RelayAsync() => Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(Token);

    public async Task<IReadOnlyList<string>> AuditOfAsync(string textId)
    {
        await RelayAsync();
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<NotificationTemplatesDbContext>().Database
            .SqlQuery<string>($"""
                SELECT CONCAT([ScopeKey], ' ', [UserId], ' ', [Changes]) AS [Value] FROM [audit].[AuditRecords]
                WHERE [EntityType] = 'notification-text' AND [EntityId] = {textId}
                """)
            .ToListAsync(Token);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}

public sealed class TemplateAdmin(
    HttpClient client,
    string path
)
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public Task<HttpResponseMessage> GetAsync(string rest = "") => client.GetAsync(Url(rest), Token);

    public async Task<JsonNode> ReadAsync(string rest = "")
    {
        using var response = await GetAsync(rest);
        await response.AssertStatusAsync(System.Net.HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<JsonNode>(Token))!;
    }

    public Task<HttpResponseMessage> ChangeAsync(string rest, string title, string body, long version) =>
        SendAsync(HttpMethod.Put, rest, version, new { title, body });

    public Task<HttpResponseMessage> ResetAsync(string rest, long version) =>
        SendAsync(HttpMethod.Delete, rest, version, body: null);

    public Task<HttpResponseMessage> TryAsync(string rest, string title, string body) =>
        client.PostAsJsonAsync(Url(rest), new { title, body }, Token);

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string rest, long version, object? body)
    {
        using var request = new HttpRequestMessage(method, Url(rest));
        if (body is not null)
            request.Content = JsonContent.Create(body);
        request.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{version}\""));
        return await client.SendAsync(request, Token);
    }

    private Uri Url(string rest) => new($"/api/moderato/notification-templates{path}{rest}", UriKind.Relative);
}
