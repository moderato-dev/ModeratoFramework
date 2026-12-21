using Microsoft.Extensions.DependencyInjection;
using Moderato.Jobs;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging;
using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

/// <summary>
/// Each host registers its own modules (ADR-0044): every subscription and job a host declares must be run by at least
/// one host (its transport receives, its job adapter processes), or it would never run.
/// </summary>
public sealed class RunningEveryBackgroundWorkSomewhere
{
    private const string OrderPaid = "billing.order-paid";
    private const string SendReceipt = "billing.send-receipt";

    [Fact]
    public void One_host_that_receives_and_processes_its_own_work_passes() =>
        HostConventions.EverySubscriptionAndJobHasAHost(
            Host(isReceiving: true, isProcessing: true, [OrderPaid], [SendReceipt]));

    [Fact]
    public void A_web_host_that_only_sends_and_enqueues_passes_next_to_a_worker_that_runs_the_same_work() =>
        HostConventions.EverySubscriptionAndJobHasAHost(
            Host(isReceiving: false, isProcessing: false, [OrderPaid], [SendReceipt]),
            Host(isReceiving: true, isProcessing: true, [OrderPaid], [SendReceipt]));

    [Fact]
    public void A_subscription_no_host_receives_fails_and_names_it()
    {
        var message = Violations.Of(() => HostConventions.EverySubscriptionAndJobHasAHost(
            Host(isReceiving: false, isProcessing: true, [OrderPaid], [SendReceipt]),
            Host(isReceiving: true, isProcessing: true, [], [SendReceipt])));

        Assert.Contains($"subscription {OrderPaid}", message, StringComparison.Ordinal);
        Assert.DoesNotContain(SendReceipt, message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_job_no_host_processes_fails_and_names_it()
    {
        var message = Violations.Of(() => HostConventions.EverySubscriptionAndJobHasAHost(
            Host(isReceiving: true, isProcessing: false, [OrderPaid], [SendReceipt])));

        Assert.Contains($"job {SendReceipt}", message, StringComparison.Ordinal);
        Assert.DoesNotContain(OrderPaid, message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_host_without_a_transport_or_job_adapter_runs_nothing()
    {
        var services = new ServiceCollection()
            .AddSingleton<IMessagingRegistry>(new Registry([OrderPaid]))
            .BuildServiceProvider();

        var message = Violations.Of(() => HostConventions.EverySubscriptionAndJobHasAHost(services));

        Assert.Contains($"subscription {OrderPaid}", message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_in_process_subscription_and_an_in_memory_job_of_the_web_host_are_not_run_by_a_worker()
    {
        var message = Violations.Of(() => HostConventions.EverySubscriptionAndJobHasAHost(
            Host(isReceiving: false, isProcessing: false, [OrderPaid], [SendReceipt], isCrossProcess: false),
            Host(isReceiving: true, isProcessing: true, [OrderPaid], [SendReceipt], isCrossProcess: false)));

        Assert.Contains($"subscription {OrderPaid}", message, StringComparison.Ordinal);
        Assert.Contains($"job {SendReceipt}", message, StringComparison.Ordinal);
    }

    [Fact]
    public void In_memory_work_of_the_web_host_is_not_run_by_a_worker_that_crosses_processes()
    {
        var message = Violations.Of(() => HostConventions.EverySubscriptionAndJobHasAHost(
            Host(isReceiving: false, isProcessing: false, [OrderPaid], [SendReceipt], isCrossProcess: false),
            Host(isReceiving: true, isProcessing: true, [OrderPaid], [SendReceipt], isCrossProcess: true)));

        Assert.Contains($"subscription {OrderPaid}", message, StringComparison.Ordinal);
        Assert.Contains($"job {SendReceipt}", message, StringComparison.Ordinal);
    }

    [Fact]
    public void Hosts_that_do_not_cross_processes_pass_when_each_runs_its_own_work() =>
        HostConventions.EverySubscriptionAndJobHasAHost(
            Host(isReceiving: true, isProcessing: true, [OrderPaid], [SendReceipt], isCrossProcess: false),
            Host(isReceiving: true, isProcessing: true, [OrderPaid], [SendReceipt], isCrossProcess: false));

    [Fact]
    public void No_hosts_at_all_fails_instead_of_passing_trivially() =>
        Assert.Throws<ArgumentException>(() => HostConventions.EverySubscriptionAndJobHasAHost());

    private static ServiceProvider Host(
        bool isReceiving,
        bool isProcessing,
        string[] subscriptions,
        string[] jobs,
        bool isCrossProcess = true) =>
        new ServiceCollection()
            .AddSingleton<IMessagingRegistry>(new Registry(subscriptions))
            .AddSingleton(new MessageReceiving(isReceiving, isCrossProcess))
            .AddSingleton<IJobRegistry>(new Jobs(jobs))
            .AddSingleton(new JobProcessing(isProcessing, isCrossProcess))
            .BuildServiceProvider();

    private sealed class Registry(
        string[] subscriptions
    ) : IMessagingRegistry
    {
        public IReadOnlyList<string> Modules => ["billing"];

        public IReadOnlyList<MessagePublication> Publications => [];

        public IReadOnlyList<MessageSubscription> Subscriptions =>
            [
                .. subscriptions.Select(
                    name => new MessageSubscription(
                        name,
                        "billing",
                        "orders.order-paid.v1",
                        typeof(object),
                        typeof(object)))
            ];

        public IReadOnlyList<DomainEventHandlerRegistration> DomainEventHandlers => [];

        public IReadOnlyList<MessageSubscription> SubscriptionsFor(string messageType) => Subscriptions;
    }

    private sealed class Jobs(
        string[] names
    ) : IJobRegistry
    {
        public IReadOnlyList<string> JobNames => names;
    }
}
