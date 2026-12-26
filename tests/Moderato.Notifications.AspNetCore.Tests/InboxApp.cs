using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Notifications.Abstractions;
using Moderato.Notifications.Inbox;
using Moderato.Testing.Integration;

namespace Moderato.Notifications.AspNetCore.Tests;

internal sealed class InboxApp : IAsyncDisposable
{
    public const string TenantHeader = "X-Test-Tenant";

    private readonly WebApplication _app;

    private InboxApp(WebApplication app)
    {
        _app = app;
        Client = app.GetTestClient();
        Store = app.Services.GetRequiredService<InMemoryNotificationInboxStore>();
    }

    public HttpClient Client { get; }

    public InMemoryNotificationInboxStore Store { get; }

    public static async Task<InboxApp> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthorization();
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<InMemoryNotificationInboxStore>();
        builder.Services.AddSingleton<INotificationInboxStore>(
            p => p.GetRequiredService<InMemoryNotificationInboxStore>());
        builder.Services.AddScoped<ITenantContext, HeaderTenant>();
        builder.Services.AddModeratoNotificationInbox(o =>
        {
            o.PollInterval = TimeSpan.FromSeconds(45);
            o.Retention = TimeSpan.FromDays(30);
        });
        builder.Services.AddModeratoNotificationInboxApi();
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapNotificationInbox();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return new InboxApp(app);
    }

    public Task Send(string user, Guid? tenant, Guid? id = null) =>
        new InboxChannel(Store).SendAsync(
            new NotificationDelivery(
                id ?? Guid.NewGuid(), "tickets.assigned", user, NotificationChannels.Inbox, "en", "Title", "Body",
                new DateTimeOffset(2026, 12, 25, 10, 0, 0, TimeSpan.Zero))
            { TenantId = tenant },
            CancellationToken.None);

    public static HttpRequestMessage As(
        string user, HttpMethod method, string url, Guid? tenant = null, object? body = null)
    {
        var request = new HttpRequestMessage(method, url);
        request.Headers.Add(TestAuthenticationHeaders.UserId, user);
        if (tenant is { } t)
            request.Headers.Add(TenantHeader, t.ToString());

        if (body is not null)
            request.Content = JsonContent.Create(body);

        return request;
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }

    private sealed class HeaderTenant(
        IHttpContextAccessor http
    ) : ITenantContext
    {
        public TenantId? TenantId =>
            http.HttpContext?.Request.Headers[TenantHeader].ToString() is { Length: > 0 } header
                ? new TenantId(Guid.Parse(header))
                : null;
    }
}
