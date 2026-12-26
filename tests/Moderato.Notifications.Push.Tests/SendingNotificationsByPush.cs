using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Notifications.Abstractions;
using Moderato.WebPush;

namespace Moderato.Notifications.Push.Tests;

public sealed class SendingNotificationsByPush
{
    private static readonly DateTimeOffset Now = new(2026, 12, 25, 10, 0, 0, TimeSpan.Zero);
    private static readonly WebPushSubscription Phone = new("https://push.example.com/phone", "p", "a");
    private static readonly WebPushSubscription Laptop = new("https://push.example.com/laptop", "p", "a");

    private readonly InMemoryPushDeviceStore _devices = new();
    private readonly FakeSender _sender = new();
    private readonly PushChannel _channel;

    public SendingNotificationsByPush() =>
        _channel = new PushChannel(_devices, _sender, new Translator(), NullLogger<PushChannel>.Instance);

    private static NotificationDelivery Delivery(
        NotificationLockScreen? lockScreen, string body = "Ticket 7 is yours") =>
        new(Guid.NewGuid(), "tickets.assigned", "u1", NotificationChannels.Push, "en", "Assigned", body, Now)
        {
            LockScreen = lockScreen,
        };

    private async Task Register(WebPushSubscription subscription, string user = "u1") =>
        await _devices.AddAsync(
            new PushDevice(
                Guid.NewGuid(), user, subscription.Endpoint, subscription.P256dh, subscription.Auth),
            CancellationToken.None);

    private JsonElement Sent(int index) => JsonDocument.Parse(_sender.Payloads[index]).RootElement;

    [Fact]
    public async Task A_type_with_details_shows_title_and_body_and_opens_the_detail_screen()
    {
        await Register(Phone);
        var delivery = Delivery(NotificationLockScreen.Details);

        await _channel.SendAsync(delivery, CancellationToken.None);

        var payload = Sent(0);
        Assert.Equal("Assigned", payload.GetProperty("title").GetString());
        Assert.Equal("Ticket 7 is yours", payload.GetProperty("body").GetString());
        Assert.Equal($"/notifications/{delivery.Id}", payload.GetProperty("url").GetString());
    }

    [Fact]
    public async Task A_body_in_markdown_is_sent_as_plain_text()
    {
        await Register(Phone);

        await _channel.SendAsync(
            Delivery(NotificationLockScreen.Details, "**Ticket** 7 is [yours](https://a.example)"),
            CancellationToken.None);

        Assert.Equal("Ticket 7 is yours", Sent(0).GetProperty("body").GetString());
    }

    [Fact]
    public async Task A_push_opens_the_detail_screen_on_the_address_of_the_tenant()
    {
        await Register(Phone);
        var delivery = Delivery(NotificationLockScreen.Details) with { TenantId = Guid.NewGuid() };
        var channel = new PushChannel(
            _devices, _sender, new Translator(), NullLogger<PushChannel>.Instance, new PathLinks());

        await channel.SendAsync(delivery, CancellationToken.None);

        Assert.Equal($"/t/acme/notifications/{delivery.Id}", Sent(0).GetProperty("url").GetString());
    }

    private sealed class PathLinks : ITenantLinks
    {
        public ValueTask<string> PathOfAsync(
            TenantId tenant, string localPath, CancellationToken cancellationToken) =>
            ValueTask.FromResult("/t/acme" + localPath);

        public ValueTask<Uri> UriOfAsync(
            TenantId tenant, Uri appUrl, string localPath, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    [Theory]
    [InlineData(NotificationLockScreen.Neutral)]
    [InlineData(null)]
    public async Task A_neutral_type_or_a_type_that_did_not_say_shows_the_neutral_text(
        NotificationLockScreen? lockScreen)
    {
        await Register(Phone);

        await _channel.SendAsync(Delivery(lockScreen), CancellationToken.None);

        var payload = Sent(0);
        Assert.Equal("neutral:en", payload.GetProperty("title").GetString());
        Assert.Equal("", payload.GetProperty("body").GetString());
        Assert.DoesNotContain("Ticket 7", payload.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Every_device_of_the_user_gets_it_and_other_users_do_not()
    {
        await Register(Phone);
        await Register(Laptop);
        await Register(new WebPushSubscription("https://push.example.com/other", "p", "a"), "u2");

        await _channel.SendAsync(Delivery(NotificationLockScreen.Details), CancellationToken.None);

        Assert.Equal([Phone.Endpoint, Laptop.Endpoint], _sender.Endpoints);
    }

    [Fact]
    public async Task A_device_the_push_service_reports_gone_is_removed_and_the_others_still_get_it()
    {
        await Register(Phone);
        await Register(Laptop);
        _sender.Outcomes[Phone.Endpoint] = new WebPushResult(WebPushOutcome.SubscriptionGone, 410);

        await _channel.SendAsync(Delivery(NotificationLockScreen.Details), CancellationToken.None);

        Assert.Equal(2, _sender.Endpoints.Count);
        var left = await _devices.ForUserAsync("u1", CancellationToken.None);
        Assert.Equal([Laptop.Endpoint], left.Select(d => d.Endpoint));
    }

    [Fact]
    public async Task A_failed_send_keeps_the_device_and_does_not_stop_the_others()
    {
        await Register(Phone);
        await Register(Laptop);
        _sender.Outcomes[Phone.Endpoint] = new WebPushResult(WebPushOutcome.Failed, 503);

        await _channel.SendAsync(Delivery(NotificationLockScreen.Details), CancellationToken.None);

        Assert.Equal(2, _sender.Endpoints.Count);
        Assert.Equal(2, (await _devices.ForUserAsync("u1", CancellationToken.None)).Count);
    }

    [Fact]
    public async Task A_device_that_throws_is_logged_and_the_others_still_get_it()
    {
        await Register(Phone);
        await Register(Laptop);
        _sender.Throws.Add(Phone.Endpoint);

        await _channel.SendAsync(Delivery(NotificationLockScreen.Details), CancellationToken.None);

        Assert.Equal([Phone.Endpoint, Laptop.Endpoint], _sender.Endpoints);
        Assert.Equal(2, (await _devices.ForUserAsync("u1", CancellationToken.None)).Count);
    }

    [Fact]
    public async Task A_cancelled_caller_is_not_swallowed()
    {
        await Register(Phone);
        await Register(Laptop);
        _sender.Throws.Add(Phone.Endpoint);
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAsync<HttpRequestException>(
            () => _channel.SendAsync(Delivery(NotificationLockScreen.Details), cts.Token));
    }

    [Fact]
    public void The_registration_resolves_the_channel()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IPushDeviceStore>(_devices);
        services.AddSingleton<IPushSender>(_sender);
        services.AddSingleton<INotificationTranslator>(new Translator());
        services.AddModeratoNotificationPush();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        var channel = Assert.Single(scope.ServiceProvider.GetServices<INotificationChannel>());

        Assert.IsType<PushChannel>(channel);
    }

    [Fact]
    public async Task A_long_body_is_cut_to_fit_one_push_message()
    {
        await Register(Phone);

        await _channel.SendAsync(
            Delivery(NotificationLockScreen.Details, new string('x', 10_000)), CancellationToken.None);

        Assert.InRange(_sender.Payloads[0].Length, 1, 3993);
    }

    [Fact]
    public async Task The_same_endpoint_is_stored_once()
    {
        await Register(Phone);
        await Register(Phone);

        Assert.Single(await _devices.ForUserAsync("u1", CancellationToken.None));
    }

    private sealed class Translator : INotificationTranslator
    {
        public string Translate(NotificationText text, string language) => $"neutral:{language}";
    }

    private sealed class FakeSender : IPushSender
    {
        public List<byte[]> Payloads { get; } = [];
        public List<string> Endpoints { get; } = [];
        public Dictionary<string, WebPushResult> Outcomes { get; } = [];
        public HashSet<string> Throws { get; } = [];

        public Task<WebPushResult> SendAsync(
            WebPushSubscription subscription, byte[] payload, CancellationToken cancellationToken)
        {
            Payloads.Add(payload);
            Endpoints.Add(subscription.Endpoint);
            if (Throws.Contains(subscription.Endpoint))
                throw new HttpRequestException("push service unreachable");

            var outcome = Outcomes.GetValueOrDefault(subscription.Endpoint)
                ?? new WebPushResult(WebPushOutcome.Delivered, 201);
            return Task.FromResult(outcome);
        }
    }
}
