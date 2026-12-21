using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;
using Moderato.Testing.Architecture;

namespace Ticketing.ConventionTests;

/// <summary>The messaging rules (messaging.md), checked on the running host's registry of all modules.</summary>
public sealed class FollowingTheMessagingConventions(
    AppHost host
) : IClassFixture<AppHost>
{
    private static readonly Assembly[] ApplicationAssemblies =
    [
        Assembly.Load("Catalog.Application"),
        Assembly.Load("Reservations.Application"),
        Assembly.Load("Payments.Application"),
    ];

    [Fact]
    public void Every_message_handler_is_registered() =>
        MessagingConventions.EveryHandlerIsRegistered(
            host.Services.GetRequiredService<IMessagingRegistry>(),
            ApplicationAssemblies);

    [Fact]
    public void Every_subscribed_event_is_published_by_a_module() =>
        MessagingConventions.EverySubscribedEventIsPublished(host.Services.GetRequiredService<IMessagingRegistry>());
}
