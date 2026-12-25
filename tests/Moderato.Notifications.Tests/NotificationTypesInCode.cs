using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Notifications.Abstractions;

namespace Moderato.Notifications.Tests;

public sealed class NotificationTypesInCode
{
    [Fact]
    public void A_type_declares_key_channels_actions_and_recipient_rule_in_code()
    {
        var type = new Harness().Type("tickets.assigned");

        Assert.Equal("the assignee", type.RecipientRule);
        Assert.Equal([NotificationChannels.Inbox, NotificationChannels.Mail], type.Channels);
        Assert.Equal(["open", "read"], type.Actions.Select(a => a.Key));
    }

    [Fact]
    public void A_key_that_is_not_module_dot_kebab_name_fails_at_start() =>
        Assert.Contains("must be <module>.<kebab-name>", Assert.Throws<InvalidOperationException>(
            () => new Harness(NotificationTypeDefinition.Of<BadKey>)).Message, StringComparison.Ordinal);

    [Fact]
    public void A_type_with_push_must_say_what_the_lock_screen_shows() =>
        Assert.Contains("lock screen", Assert.Throws<InvalidOperationException>(
            () => new Harness(NotificationTypeDefinition.Of<PushWithoutLockScreen>)).Message, StringComparison.Ordinal);

    [Fact]
    public void Two_types_with_one_key_fail_at_start() =>
        Assert.Contains("registered twice", Assert.Throws<InvalidOperationException>(
            () => new Harness(
                NotificationTypeDefinition.Of<TicketAssigned>, NotificationTypeDefinition.Of<TicketAssigned>)).Message,
            StringComparison.Ordinal);

    [Fact]
    public void The_builder_queues_the_model_with_the_link_of_the_type_and_needs_a_type_first()
    {
        var stager = new RecordingStager();
        var builder = new NotificationBuilder(stager, new FixedTime(Harness.Now), Guid.Empty, "u1");

        Assert.Throws<InvalidOperationException>(builder.Queue);
        builder.Send(new TicketAssigned("T-1", "7")).Queue();

        var queued = Assert.Single(stager.Staged);
        Assert.Equal("tickets.assigned", queued.TypeKey);
        Assert.Equal(new NotificationEntityLink("ticket", "7"), queued.About);
        Assert.Equal(Guid.Empty, queued.TenantId);
    }

    [Fact]
    public void The_builder_can_link_another_item_and_force_a_language()
    {
        var stager = new RecordingStager();

        new NotificationBuilder(stager, new FixedTime(Harness.Now), null, "u1")
            .Send(new TicketAssigned("T-1", "7")).About("project", "9").InLanguage("fr").Queue();

        var queued = stager.Staged.Single();
        Assert.Equal(new NotificationEntityLink("project", "9"), queued.About);
        Assert.Equal("fr", queued.Language);
    }

    [Fact]
    public async Task A_wrong_type_fails_when_the_host_starts_and_not_at_the_first_dispatch()
    {
        var services = new ServiceCollection();
        services.AddModeratoNotifications();
        services.AddNotificationType<BadKey>();
        await using var provider = services.BuildServiceProvider();

        var start = provider.GetServices<IHostedService>().Select(s => s.StartAsync(CancellationToken.None));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Task.WhenAll(start));
        Assert.Contains("must be <module>.<kebab-name>", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_type_registered_twice_fails_when_the_host_starts()
    {
        var services = new ServiceCollection();
        services.AddModeratoNotifications();
        services.AddNotificationType<PasswordChanged>();
        services.AddNotificationType<PasswordChanged>();
        await using var provider = services.BuildServiceProvider();

        var start = provider.GetServices<IHostedService>().Select(s => s.StartAsync(CancellationToken.None));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Task.WhenAll(start));
        Assert.Contains("registered twice", error.Message, StringComparison.Ordinal);
    }
}
