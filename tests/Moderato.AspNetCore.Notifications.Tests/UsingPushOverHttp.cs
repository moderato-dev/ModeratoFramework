using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Notifications.Abstractions;
using Moderato.Notifications.Push;
using Moderato.Testing.Integration;
using Moderato.WebPush;

namespace Moderato.AspNetCore.Notifications.Tests;

public sealed class UsingPushOverHttp
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_browser_gets_the_public_key_and_saves_its_subscription_for_the_signed_in_user()
    {
        var keys = VapidKeys.Generate();
        await using var host = await StartAsync(keys);

        var key = await host.Client.SendAsync(InboxApp.As("u1", HttpMethod.Get, "/api/notifications/push/key"), Ct);
        var save = await host.Client.SendAsync(Save("u1", Subscription("https://push.example/a")), Ct);

        Assert.Equal(keys.PublicKey, (await key.Content.ReadFromJsonAsync<KeyBody>(Ct))!.PublicKey);
        Assert.Equal(HttpStatusCode.NoContent, save.StatusCode);
        var device = (await host.Store.ForUserAsync("u1", Ct)).Single();
        Assert.Equal("https://push.example/a", device.Endpoint);
        Assert.Empty(await host.Store.ForUserAsync("u2", Ct));
    }

    [Fact]
    public async Task A_subscription_without_an_https_endpoint_or_keys_is_refused_and_anonymous_is_unauthorized()
    {
        await using var host = await StartAsync(VapidKeys.Generate());

        var http = await host.Client.SendAsync(
            Save("u1", Subscription("http://push.example/a")), Ct);
        var empty = await host.Client.SendAsync(
            Save("u1", new { endpoint = "https://push.example/a", p256dh = "", auth = "" }), Ct);
        var anonymous = await host.Client.GetAsync(new Uri("/api/notifications/push/key", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.BadRequest, http.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Empty(await host.Store.ForUserAsync("u1", Ct));
    }

    [Fact]
    public async Task Saving_the_same_browser_again_keeps_one_device()
    {
        await using var host = await StartAsync(VapidKeys.Generate());

        for (var i = 0; i < 2; i++)
            await host.Client.SendAsync(
                Save("u1", Subscription("https://push.example/a")), Ct);

        Assert.Single(await host.Store.ForUserAsync("u1", Ct));
    }

    private static HttpRequestMessage Save(string user, object body) =>
        InboxApp.As(user, HttpMethod.Put, "/api/notifications/push/devices", body: body);

    private static object Subscription(string endpoint) => new { endpoint, p256dh = "BKey", auth = "secret" };

    private static async Task<PushHost> StartAsync(VapidKeys keys)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
        builder.WebHost.UseTestServer();
        builder.Services.AddAuthorization();
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.AddSingleton<InMemoryPushDeviceStore>();
        builder.Services.AddSingleton<IPushDeviceStore>(p => p.GetRequiredService<InMemoryPushDeviceStore>());
        builder.Services.Configure<WebPushOptions>(o => o.PublicKey = keys.PublicKey);
        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapNotificationPush();
        await app.StartAsync(Ct);
        return new PushHost(app);
    }

    private sealed class PushHost(
        WebApplication app
    ) : IAsyncDisposable
    {
        public HttpClient Client { get; } = app.GetTestClient();

        public InMemoryPushDeviceStore Store { get; } = app.Services.GetRequiredService<InMemoryPushDeviceStore>();

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await app.DisposeAsync();
        }
    }

    private sealed record KeyBody(string PublicKey);
}
