using Moderato.Modules.MailTemplates.Infrastructure.Database;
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
using Moderato.Mail;
using Moderato.Mail.Abstractions;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.Modules.Audit;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Mail;
using Moderato.Modules.MailTemplates.Domain;
using Moderato.Modules.MailTemplates.Infrastructure;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.Modules.MailTemplates.Tests.Fixtures;

public sealed class ShopApp : IAsyncDisposable
{
    public const string Admin = "0193f000-0000-7000-8000-000000000042";

    public static readonly TenantId Acme = new(new Guid("0193f000-0000-7000-8000-0000000000a1"));
    public static readonly TenantId Other = new(new Guid("0193f000-0000-7000-8000-0000000000a2"));

    private readonly WebApplication _app;

    private ShopApp(WebApplication app, SentMails sent)
    {
        _app = app;
        Sent = sent;
    }

    public SentMails Sent { get; }

    public IServiceProvider Services => _app.Services;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<ShopApp> StartAsync(
        string connectionString,
        Action<MailTemplatesModuleBuilder>? configure = null,
        string? email = "ada@shop.test",
        bool hasTenants = true)
    {
        var sent = new SentMails();
        var app = Build(connectionString, configure, email, hasTenants, sent);
        await app.StartAsync(Token);
        return new ShopApp(app, sent);
    }

    private static WebApplication Build(
        string connectionString,
        Action<MailTemplatesModuleBuilder>? configure,
        string? email,
        bool hasTenants,
        SentMails sent)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Default"] = connectionString,
            ["Moderato:Mail:AppName"] = "Shop",
            ["Moderato:Mail:AppUrl"] = "https://shop.test",
            ["Moderato:Mail:System:Address"] = "noreply@shop.test",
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
            document.Info.Title = "Moderato.Modules.MailTemplates";
            return Task.CompletedTask;
        }));
        builder.Services.AddModeratoOpenApi();
        builder.Services.AddModeratoLocalization(
            localization => localization.AddFrameworkResources(typeof(ShopApp).Assembly));
        builder.Services.AddMailTemplate<OrderPlaced>();
        builder.Services.AddMailTemplate<Invoice>();
        builder.Services.AddMailTemplate<SecurityNotice>();
        builder.Services.AddSingleton<IMailTransport>(sent);
        builder.Services.AddSingleton<IUserProfiles>(new Profiles(email));
        builder.AddMailTemplatesModule(texts =>
        {
            texts.UseSqlServerConnectionString("MailTemplates", fallbackName: "Default").UseLanguages("en", "nl");
            (configure ?? Choices)(texts);
        });
        // The document of the frontend holds this module only.
        if (connectionString.Length > 0)
        {
            builder.AddMailModule(mail => mail
                .UsedBy(MailTemplatesModule.ModuleName)
                .UseSqlServerConnectionString("Mail", fallbackName: "Default"));
            builder.AddAuditModule(
                audit => audit.AuditedModules(MailTemplatesModule.ModuleName).UseSqlServer(connectionString));
        }
        else
        {
            builder.Services.AddModeratoMail(builder.Configuration);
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
        Build("", configure: null, email: null, hasTenants: true, new SentMails());

    private static void Choices(MailTemplatesModuleBuilder texts) => texts
        .EditableBy<OrderPlaced>(MailTextEditors.PlatformAndTenantAdmin)
        .EditableBy<Invoice>(MailTextEditors.PlatformAdmin)
        .OthersEditableBy(MailTextEditors.None);

    public MailAdmin PlatformAdmin(params string[] permissions) => AdminOf(tenantId: null, "/platform/texts",
        permissions.Length > 0 ? permissions : [MailTemplatesPermissions.ManagePlatform]);

    public MailAdmin TenantAdmin(TenantId tenantId) =>
        AdminOf(tenantId, "/texts", [MailTemplatesPermissions.ManageTenant]);

    private MailAdmin AdminOf(TenantId? tenantId, string path, string[] permissions)
    {
        var client = _app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.UserId, Admin);
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.Permissions, string.Join(',', permissions));
        if (tenantId is { } id)
            client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.TenantId, id.ToString());
        return new MailAdmin(client, path);
    }

    public async Task<MailContent> RenderAsync(IMailTemplate mail, string language, TenantId? tenantId)
    {
        await using var scope = Services.CreateAsyncScope();
        var context = new MailContext(
            new MailApp("Shop", new("https://shop.test")),
            Tenant: null,
            new MailRecipientContext("Tim", language, "UTC"),
            new MailLinks(
                new("https://shop.test/"),
                new("https://shop.test/a"), new("https://shop.test/b"), new("https://shop.test/c")),
            DateTimeOffset.UnixEpoch,
            new MailSenderContext("system", null, "noreply@shop.test"))
        {
            TenantId = tenantId?.Value,
        };
        return await scope.ServiceProvider.GetRequiredService<IMailRenderer>().RenderAsync(mail, context, Token);
    }

    public Task RelayAsync() => Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(Token);

    public async Task<IReadOnlyList<string>> AuditOfAsync(string textId)
    {
        await RelayAsync();
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MailTemplatesDbContext>().Database
            .SqlQuery<string>($"""
                SELECT CONCAT([ScopeKey], ' ', [UserId], ' ', [Changes]) AS [Value] FROM [audit].[AuditRecords]
                WHERE [EntityType] = 'mail-text' AND [EntityId] = {textId}
                """)
            .ToListAsync(Token);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private sealed class Profiles(
        string? email
    ) : IUserProfiles
    {
        public Task<UserProfileDetails?> FindAsync(Guid appUserId, CancellationToken cancellationToken) =>
            Task.FromResult<UserProfileDetails?>(new UserProfileDetails
            {
                AppUserId = appUserId,
                Name = "Ada",
                Email = email,
                IsEmailVerified = true,
                Fields = new Dictionary<string, string>(),
            });
    }
}

public sealed class SentMails : IMailTransport
{
    private readonly TaskCompletionSource<OutgoingMail> _first = new();

    public string Provider => "test";

    public bool IsDevCatcher => true;

    public Task<OutgoingMail> First => _first.Task.WaitAsync(TimeSpan.FromSeconds(20));

    public Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken)
    {
        _first.TrySetResult(mail);
        return Task.CompletedTask;
    }
}

public sealed class MailAdmin(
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

    public Task<HttpResponseMessage> ChangeAsync(string rest, string subject, string body, long version) =>
        SendAsync(HttpMethod.Put, rest, version, new { subject, body });

    public Task<HttpResponseMessage> ResetAsync(string rest, long version) =>
        SendAsync(HttpMethod.Delete, rest, version, body: null);

    public Task<HttpResponseMessage> TryAsync(string rest, string subject, string body) =>
        client.PostAsJsonAsync(Url(rest), new { subject, body }, Token);

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string rest, long version, object? body)
    {
        using var request = new HttpRequestMessage(method, Url(rest));
        if (body is not null)
            request.Content = JsonContent.Create(body);
        request.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{version}\""));
        return await client.SendAsync(request, Token);
    }

    private Uri Url(string rest) => new($"/api/moderato/mail-templates{path}{rest}", UriKind.Relative);
}
