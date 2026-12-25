using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moderato.Messaging.Abstractions;

namespace Moderato.Messaging.InProcess;

/// <summary>Registers the in-process transport and the in-memory stores.</summary>
public static class InProcessMessagingExtensions
{
    /// <summary>Delivers messages inside this process (modular monolith, tests): the relay hands each message to the
    /// subscribing modules' handlers. Durability comes from the outbox store, not the transport.</summary>
    /// <param name="builder">The host's messaging builder.</param>
    /// <returns>The same builder.</returns>
    public static ModeratoMessagingBuilder UseInProcess(this ModeratoMessagingBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        // delivers inside the sending host
        builder.Services.AddSingleton(new MessageReceiving(IsEnabled: true, IsCrossProcess: false));
        return builder.UseTransport(provider => new InProcessTransport(
            provider.GetRequiredService<IMessagePump>(),
            provider.GetRequiredService<IMessagingRegistry>(),
            provider.GetService<ILogger<InProcessTransport>>() ?? NullLogger<InProcessTransport>.Instance));
    }

    /// <summary>Gives the module an <see cref="InMemoryOutboxStore"/> and an <see cref="InMemoryInboxStore"/> (keyed
    /// singletons). Not durable, not transactional: tests and "no infrastructure" flow tests only.</summary>
    /// <param name="builder">The module's messaging builder.</param>
    /// <returns>The same builder.</returns>
    public static ModuleMessagingBuilder UseInMemoryStores(this ModuleMessagingBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddKeyedSingleton<IOutboxStore>(builder.Module, (provider, _) =>
            new InMemoryOutboxStore(
                provider.GetService<TimeProvider>() ?? TimeProvider.System,
                provider.GetService<IOutboxSignal>()));
        builder.Services.AddSingleton<IDeadLetters>(
            provider => (IDeadLetters)provider.GetRequiredKeyedService<IOutboxStore>(builder.Module));
        builder.Services.AddKeyedSingleton<IOutboxUnitOfWork>(builder.Module, (_, _) => new InMemoryOutboxUnitOfWork());
        builder.Services.AddKeyedSingleton<IInboxStore>(builder.Module, (_, _) => new InMemoryInboxStore());
        return builder;
    }
}
