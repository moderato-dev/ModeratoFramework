using System.Reflection;
using Moderato.Messaging.Abstractions;
using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class MessageHandlersAndPublishers : IDisposable
{
    private readonly Sample _sample = new();
    private readonly Assembly _application;

    public MessageHandlersAndPublishers() => _application = _sample.Add("Banking.Application", """
        using System.Threading;
        using System.Threading.Tasks;
        using Moderato.Contracts;
        using Moderato.Domain;
        using Moderato.Messaging.Abstractions;
        namespace Banking.Application.Accounts
        {
            public sealed record AccountOpened(long AccountId) : IDomainEvent;
            public sealed record AccountOpenedIntegrationEvent(long AccountId) : IIntegrationEvent<AccountOpenedIntegrationEvent>
            {
                public static string MessageType => "banking.account-opened.v1";
            }
            public sealed record PaymentReceivedIntegrationEvent(long AccountId) : IIntegrationEvent<PaymentReceivedIntegrationEvent>
            {
                public static string MessageType => "psp.payment-received.v1";
            }
            public sealed class PublishAccountOpened : IDomainEventHandler<AccountOpened>
            {
                public ValueTask HandleAsync(AccountOpened domainEvent, IOutbox outbox, CancellationToken cancellationToken) => ValueTask.CompletedTask;
            }
            public sealed class RecordAccountOpened : IIntegrationEventHandler<AccountOpenedIntegrationEvent>
            {
                public Task<MessageOutcome> HandleAsync(AccountOpenedIntegrationEvent integrationEvent, MessageContext context, CancellationToken cancellationToken) =>
                    Task.FromResult(MessageOutcome.Handled);
            }
            public sealed class BookPayment : IIntegrationEventHandler<PaymentReceivedIntegrationEvent>
            {
                public Task<MessageOutcome> HandleAsync(PaymentReceivedIntegrationEvent integrationEvent, MessageContext context, CancellationToken cancellationToken) =>
                    Task.FromResult(MessageOutcome.Handled);
            }
            public abstract class HandlerBase : IIntegrationEventHandler<AccountOpenedIntegrationEvent>
            {
                public abstract Task<MessageOutcome> HandleAsync(AccountOpenedIntegrationEvent integrationEvent, MessageContext context, CancellationToken cancellationToken);
            }
        }
        """);

    public void Dispose() => _sample.Dispose();

    private Type Type(string name) => _application.GetType($"Banking.Application.Accounts.{name}", throwOnError: true)!;

    private MessageSubscription Subscription(string eventType, string messageType, string handler) =>
        new($"banking.{messageType}", "banking", messageType, Type(eventType), Type(handler));

    private StubRegistry Wired() => new(
        [new MessagePublication("banking", "banking.account-opened.v1", Type("AccountOpenedIntegrationEvent"))],
        [
            Subscription("AccountOpenedIntegrationEvent", "banking.account-opened.v1", "RecordAccountOpened"),
            Subscription("PaymentReceivedIntegrationEvent", "psp.payment-received.v1", "BookPayment"),
        ],
        [new DomainEventHandlerRegistration("banking", Type("AccountOpened"), Type("PublishAccountOpened"))]);

    [Fact]
    public void Handlers_that_are_all_registered_conform() =>
        MessagingConventions.EveryHandlerIsRegistered(Wired(), [_application]);

    [Fact]
    public void Every_handler_registered_nowhere_is_listed()
    {
        var registry = new StubRegistry([], [Subscription("AccountOpenedIntegrationEvent", "banking.account-opened.v1", "RecordAccountOpened")], []);

        var message = Violations.Of(() => MessagingConventions.EveryHandlerIsRegistered(registry, [_application]));

        Assert.Contains("Banking.Application.Accounts.BookPayment", message, StringComparison.Ordinal);
        Assert.Contains("Banking.Application.Accounts.PublishAccountOpened", message, StringComparison.Ordinal);
        Assert.DoesNotContain("RecordAccountOpened", message, StringComparison.Ordinal);
        Assert.DoesNotContain("HandlerBase", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Subscriptions_to_events_published_in_the_app_or_marked_as_published_elsewhere_conform() =>
        MessagingConventions.EverySubscribedEventIsPublished(Wired(), Type("PaymentReceivedIntegrationEvent"));

    [Fact]
    public void Every_subscription_nobody_publishes_is_listed()
    {
        var message = Violations.Of(() => MessagingConventions.EverySubscribedEventIsPublished(Wired()));

        Assert.Contains("banking.psp.payment-received.v1 (PaymentReceivedIntegrationEvent)", message, StringComparison.Ordinal);
        Assert.DoesNotContain("account-opened", message, StringComparison.Ordinal);
    }

    private sealed class StubRegistry(
        IReadOnlyList<MessagePublication> publications,
        IReadOnlyList<MessageSubscription> subscriptions,
        IReadOnlyList<DomainEventHandlerRegistration> domainEventHandlers) : IMessagingRegistry
    {
        public IReadOnlyList<string> Modules { get; } = ["banking"];

        public IReadOnlyList<MessagePublication> Publications => publications;

        public IReadOnlyList<MessageSubscription> Subscriptions => subscriptions;

        public IReadOnlyList<DomainEventHandlerRegistration> DomainEventHandlers => domainEventHandlers;

        public IReadOnlyList<MessageSubscription> SubscriptionsFor(string messageType) =>
            [.. subscriptions.Where(subscription => subscription.MessageType == messageType)];
    }
}
