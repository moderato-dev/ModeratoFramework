using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Tests;

public sealed class StartingAnApp
{
    [Fact]
    public async Task An_app_with_only_the_inbox_starts_and_sends_without_a_digest_store_or_a_link_signer()
    {
        var inbox = new RecordingChannel(NotificationChannels.Inbox);
        await using var provider = App(inbox);

        await StartAsync(provider);
        await using var scope = provider.CreateAsyncScope();
        var sent = await scope.ServiceProvider.GetRequiredService<NotificationDispatcher>()
            .DispatchAsync(Harness.Queued(new TicketAssigned("T-1", "1")), CancellationToken.None);

        Assert.Equal([NotificationChannels.Inbox], sent);
        Assert.Single(inbox.Sent);
    }

    [Fact]
    public async Task An_app_that_can_send_summary_mails_does_not_start_without_a_digest_store()
    {
        await using var provider = App(new RecordingChannel(NotificationChannels.Mail));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(provider));

        Assert.Contains(nameof(INotificationDigestStore), error.Message, StringComparison.Ordinal);
        Assert.Contains(TicketAssigned.Key, error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_app_with_direct_actions_in_mails_does_not_start_without_a_link_signer()
    {
        await using var provider = App(
            new RecordingChannel(NotificationChannels.Mail),
            services => services.AddSingleton<INotificationDigestStore, FakeDigestStore>());

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => StartAsync(provider));

        Assert.Contains(nameof(INotificationLinkSigner), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_part_that_is_missing_is_named_when_it_is_asked_for()
    {
        await using var provider = App(new RecordingChannel(NotificationChannels.Inbox));
        await using var scope = provider.CreateAsyncScope();

        var runner = Assert.Throws<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<NotificationDigestRunner>());
        var links = Assert.Throws<InvalidOperationException>(
            () => scope.ServiceProvider.GetRequiredService<NotificationLinks>());

        Assert.Contains(nameof(INotificationDigestStore), runner.Message, StringComparison.Ordinal);
        Assert.Contains(nameof(INotificationLinkSigner), links.Message, StringComparison.Ordinal);
    }

    private static ServiceProvider App(INotificationChannel channel, Action<IServiceCollection>? configure = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddModeratoNotifications();
        services.AddNotificationType<TicketAssigned>();
        services.AddSingleton<INotificationUsers, FakeUsers>();
        services.AddSingleton<INotificationPreferenceStore, FakePreferences>();
        services.AddSingleton(channel);
        configure?.Invoke(services);
        // As a host in Development checks it.
        return services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private static Task StartAsync(ServiceProvider provider) =>
        Task.WhenAll(provider.GetServices<IHostedService>().Select(s => s.StartAsync(CancellationToken.None)));
}
