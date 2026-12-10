using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging;

/// <summary>Checks on start what DI cannot: one transport, an outbox store per publishing module, an inbox store per subscribing module.</summary>
internal sealed class MessagingStartupValidator(IServiceProvider services, MessagingRegistry registry)
{
    public void Validate()
    {
        _ = services.GetService<IMessageTransport>() ?? throw OutboxRelay.NoTransport();

        var keyed = services.GetRequiredService<IServiceProviderIsKeyedService>();
        foreach (var module in registry.PublishingModules)
        {
            if (!keyed.IsKeyedService(typeof(IOutboxStore), module))
            {
                throw new InvalidOperationException(
                    $"Module '{module}' publishes messages but has no {nameof(IOutboxStore)} keyed \"{module}\": add the EF Core outbox, or m.UseInMemoryStores() in tests.");
            }
        }

        foreach (var module in registry.SubscribingModules)
        {
            if (!keyed.IsKeyedService(typeof(IInboxStore), module))
            {
                throw new InvalidOperationException(
                    $"Module '{module}' subscribes to messages but has no {nameof(IInboxStore)} keyed \"{module}\": add the EF Core outbox, or m.UseInMemoryStores() in tests.");
            }
        }
    }
}
