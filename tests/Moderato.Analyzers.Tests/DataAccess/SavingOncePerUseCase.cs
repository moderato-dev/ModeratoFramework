using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<
    Moderato.Analyzers.DataAccess.SingleSaveAnalyzer>;

namespace Moderato.Analyzers.Tests.DataAccess;

public sealed class SavingOncePerUseCase
{
    private const string Application = "Orders.Application";

    private const string Ports = """
        using System.Threading.Tasks;

        namespace Microsoft.EntityFrameworkCore
        {
            public class DbContext
            {
                public Task<int> SaveChangesAsync() => Task.FromResult(0);
            }
        }

        namespace Moderato.Messaging.Abstractions
        {
            public interface IIntegrationEventHandler<T>;
        }

        public sealed class OrdersDbContext : Microsoft.EntityFrameworkCore.DbContext;

        public interface IOrderRepository
        {
            Task<string> GetAsync(int id);
            Task<bool> SaveAsync(string order);
            Task AddAsync(string order);
        }

        public interface ISeatingRepository
        {
            Task<bool> SaveAsync(string seating);
        }

        """;

    [Fact]
    public Task One_save_is_not_reported() => VerifyHandlerAsync("""
        var order = await orders.GetAsync(1);
        await orders.SaveAsync(order);
        """);

    [Fact]
    public Task A_save_of_a_second_repository_is_reported() => VerifyHandlerAsync("""
        if (!await seatings.SaveAsync("seating"))
            return;

        await orders.{|MOD0405:SaveAsync|}("order");
        """);

    [Fact]
    public Task A_second_save_through_the_same_repository_is_reported() => VerifyHandlerAsync("""
        await orders.AddAsync("order");
        await orders.{|MOD0405:SaveAsync|}("order");
        """);

    [Fact]
    public Task A_second_SaveChanges_is_reported() => VerifyHandlerAsync("""
        await db.SaveChangesAsync();
        await db.{|MOD0405:SaveChangesAsync|}();
        """);

    [Fact]
    public Task A_save_in_a_loop_is_reported() => VerifyHandlerAsync("""
        foreach (var order in new[] { "a", "b" })
            await orders.{|MOD0405:SaveAsync|}(order);
        """);

    [Fact]
    public Task One_save_in_each_branch_is_not_reported() => VerifyHandlerAsync("""
        if (id == 1)
        {
            await orders.AddAsync("order");
            return;
        }

        if (id == 2)
            await orders.SaveAsync("order");
        else
            await seatings.SaveAsync("seating");
        """);

    [Fact]
    public Task An_integration_event_handler_is_a_use_case_whatever_its_name() => Verify.VerifyAsync(Ports + """
        public sealed class ReleaseSeats(
            IOrderRepository orders,
            ISeatingRepository seatings
        ) : Moderato.Messaging.Abstractions.IIntegrationEventHandler<string>
        {
            public async Task HandleAsync()
            {
                await orders.SaveAsync("order");
                await seatings.{|MOD0405:SaveAsync|}("seating");
            }
        }
        """, Application);

    [Fact]
    public Task A_job_that_saves_one_aggregate_per_step_is_not_reported() => Verify.VerifyAsync(Ports + """
        public sealed class RecalculatePricesJob(
            ISeatingRepository seatings
        )
        {
            public async Task RunAsync()
            {
                foreach (var seating in new[] { "a", "b" })
                    await seatings.SaveAsync(seating);
            }
        }
        """, Application);

    private static Task VerifyHandlerAsync(string body) => Verify.VerifyAsync(Ports + $$"""
        public sealed class PlaceOrderHandler(
            IOrderRepository orders,
            ISeatingRepository seatings,
            OrdersDbContext db
        )
        {
            public async Task HandleAsync(int id)
            {
                _ = (orders, seatings, db, id);
                {{body}}
            }
        }
        """, Application);
}
