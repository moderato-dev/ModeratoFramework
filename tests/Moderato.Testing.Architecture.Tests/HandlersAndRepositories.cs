using System.Reflection;
using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class HandlersAndRepositories : IDisposable
{
    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void A_handler_that_reads_two_repositories_and_writes_through_one_conforms()
    {
        var application = Application("""
            public sealed class PlaceOrderHandler(IOrderRepository orders, ISeatingRepository seatings) : ICommandHandler<string, int>
            {
                public async Task<int> HandleAsync(string command, CancellationToken cancellationToken)
                {
                    await seatings.GetAsync();
                    await orders.SaveAsync();
                    return 1;
                }
            }
            public sealed class CleanUp
            {
                public async Task RunAsync(IOrderRepository orders, ISeatingRepository seatings)
                {
                    await seatings.SaveAsync();
                    await orders.SaveAsync();
                }
            }
            """);

        ModuleConventions.For(module => module.Application(application)).HandlersWriteThroughOneRepository();
    }

    [Fact]
    public void A_handler_that_writes_through_two_repositories_is_listed_also_through_a_private_method_or_a_lambda()
    {
        var application = Application("""
            public sealed class PlaceOrderHandler(IOrderRepository orders, ISeatingRepository seatings) : ICommandHandler<string, int>
            {
                public async Task<int> HandleAsync(string command, CancellationToken cancellationToken)
                {
                    await seatings.SaveAsync();
                    await StoreAsync(orders);
                    return 1;
                }
                private static async Task StoreAsync(IOrderRepository orders) => await orders.AddAsync();
            }
            public sealed class CancelOrderHandler(IOrderRepository orders, ISeatingRepository seatings) : ICommandHandler<string, int>
            {
                public async Task<int> HandleAsync(string command, CancellationToken cancellationToken)
                {
                    Func<Task> release = async () => await seatings.SaveAsync();
                    await Task.WhenAll(orders.SaveAsync(), release());
                    return 1;
                }
            }
            """);

        var message = Violations.Of(() => ModuleConventions.For(module => module.Application(application))
            .HandlersWriteThroughOneRepository());

        Assert.Contains(
            "PlaceOrderHandler writes through IOrderRepository, ISeatingRepository",
            message,
            StringComparison.Ordinal);
        Assert.Contains("CancelOrderHandler", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_generic_repository_counts_per_aggregate()
    {
        var application = Application("""
            public interface IUnitRepository<T> { Task SaveAsync(); }
            public sealed class Region;
            public sealed class Branch;
            public sealed class RenameBranchHandler(IUnitRepository<Region> regions, IUnitRepository<Branch> branches) : ICommandHandler<string, int>
            {
                public async Task<int> HandleAsync(string command, CancellationToken cancellationToken)
                {
                    await Task.WhenAll(regions.SaveAsync(), branches.SaveAsync());
                    return 1;
                }
            }
            """);

        var message = Violations.Of(() => ModuleConventions.For(module => module.Application(application))
            .HandlersWriteThroughOneRepository());

        Assert.Contains(
            "RenameBranchHandler writes through IUnitRepository<Branch>, IUnitRepository<Region>",
            message,
            StringComparison.Ordinal);
    }

    [Fact]
    public void An_integration_event_handler_is_listed_whatever_its_name()
    {
        var application = Application("""
            public sealed record OrderCancelled : IIntegrationEvent<OrderCancelled>
            {
                public static string MessageType => "orders.order-cancelled.v1";
            }
            public sealed class ReleaseSeats : IIntegrationEventHandler<OrderCancelled>
            {
                public async Task<MessageOutcome> HandleAsync(OrderCancelled integrationEvent, MessageContext context, CancellationToken cancellationToken)
                {
                    await _orders.SaveAsync();
                    await _seatings.SaveAsync();
                    return MessageOutcome.Handled;
                }
                private readonly IOrderRepository _orders = null!;
                private readonly ISeatingRepository _seatings = null!;
            }
            """);

        var message = Violations.Of(() => ModuleConventions.For(module => module.Application(application))
            .HandlersWriteThroughOneRepository());

        Assert.Contains("ReleaseSeats", message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_handler_named_as_an_exception_is_skipped()
    {
        var application = Application("""
            public sealed class ImportHandler(IOrderRepository orders, ISeatingRepository seatings) : ICommandHandler<string, int>
            {
                public async Task<int> HandleAsync(string command, CancellationToken cancellationToken)
                {
                    await Task.WhenAll(orders.SaveAsync(), seatings.SaveAsync());
                    return 1;
                }
            }
            """);
        var import = application.GetTypes().Single(type => type.Name == "ImportHandler");

        ModuleConventions.For(module => module.Application(application)).HandlersWriteThroughOneRepository(import);
    }

    private Assembly Application(string code) => _sample.Add("Ticketing.Application", $$"""
        using System;
        using System.Threading;
        using System.Threading.Tasks;
        using Moderato.Contracts;
        using Moderato.Messaging.Abstractions;
        namespace Ticketing.Application.Orders
        {
            public interface IOrderRepository { Task SaveAsync(); Task AddAsync(); }
            public interface ISeatingRepository { Task GetAsync(); Task SaveAsync(); }
            {{code}}
        }
        """);
}
