using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Idempotency;
using Moderato.EntityFrameworkCore.Idempotency.Tests.Fixtures;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.InProcess;
using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Idempotency.Tests;

/// <summary>
/// End to end on SQL Server through HTTP: a create endpoint with <c>Idempotency-Key</c> on the module's DbContext. The
/// order, its outbox message and the idempotency record commit in one transaction; a retry replays; the relay hears of
/// it after the commit only.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class CreatingThroughHttpExactlyOnce(
    IdempotencyDatabase database
) : IClassFixture<IdempotencyDatabase>,
    IAsyncLifetime
{
    private readonly CountingOutboxSignal _signal = new();
    private readonly OrdersHandlerProbe _probe = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await database.Database.ResetAsync(cancellationToken: Token);
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<TimeProvider>(
            new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero)));
        builder.Services.AddProblemDetails();
        builder.Services.AddDbContext<OrdersDbContext>(options => options.UseSqlServer(database.ConnectionString));
        builder.Services.AddMessaging(OrdersDbContext.Module, m => m
            .Publishes<OrderPlacedIntegrationEvent>()
            .UseEntityFrameworkOutbox<OrdersDbContext>());
        builder.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));
        builder.Services.AddSingleton<IOutboxSignal>(_signal);
        builder.Services.AddModeratoIdempotency();
        builder.Services.AddEntityFrameworkIdempotency<OrdersDbContext>(OrdersDbContext.Module);
        builder.Services.Configure<EntityFrameworkIdempotencyOptions>(
            options => options.LockTimeout = TimeSpan.FromMilliseconds(300));

        _app = builder.Build();
        _app.UseExceptionHandler();
        _app.UseModeratoIdempotency();
        _app.MapGroup("/orders").WithIdempotencyStore(OrdersDbContext.Module)
            .MapPost("/", PlaceOrderAsync)
            .RequireIdempotencyKey();
        await _app.StartAsync(Token);
        _client = _app.GetTestClient();
    }

    public async ValueTask DisposeAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Fact]
    public async Task Commits_the_order_its_outbox_message_and_the_record_in_one_transaction()
    {
        using var response = await PostAsync("key-commit", new PlaceOrder(1, 10m));

        await response.AssertStatusAsync(HttpStatusCode.Created);
        Assert.Equal(new Committed(Orders: 0, Messages: 0, Records: 0, Nudges: 0), _probe.SeenAfterSave);
        Assert.Equal(new Committed(Orders: 1, Messages: 1, Records: 1, Nudges: 1), await CommittedAsync(orderId: 1));
    }

    [Fact]
    public async Task Replays_the_stored_response_without_a_second_order()
    {
        using var first = await PostAsync("key-replay", new PlaceOrder(2, 20m));
        using var second = await PostAsync("key-replay", new PlaceOrder(2, 20m));

        await second.AssertStatusAsync(HttpStatusCode.Created);
        Assert.Equal("true", Assert.Single(second.Headers.GetValues(IdempotencyHeaders.Replayed)));
        Assert.Equal(first.Headers.Location, second.Headers.Location);
        Assert.Equal(await first.Content.ReadAsStringAsync(Token), await second.Content.ReadAsStringAsync(Token));
        Assert.Equal(1, _probe.Runs);
        Assert.Equal(new Committed(Orders: 1, Messages: 1, Records: 1, Nudges: 1), await CommittedAsync(orderId: 2));
    }

    [Fact]
    public async Task Answers_422_for_the_same_key_with_another_body()
    {
        using var first = await PostAsync("key-reused", new PlaceOrder(3, 30m));
        using var second = await PostAsync("key-reused", new PlaceOrder(4, 40m));

        await second.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, IdempotencyProblemCodes.KeyReused);
        Assert.Equal(0, (await CommittedAsync(orderId: 4)).Orders);
    }

    [Fact]
    public async Task Lets_one_of_two_concurrent_identical_requests_create_and_answers_the_other_409()
    {
        _probe.Hold();
        var first = PostAsync("key-concurrent", new PlaceOrder(5, 50m));
        await _probe.Entered;

        using (var second = await PostAsync("key-concurrent", new PlaceOrder(5, 50m)))
            await second.AssertProblemAsync(HttpStatusCode.Conflict, IdempotencyProblemCodes.InFlight);
        _probe.Release();
        using (var created = await first)
            await created.AssertStatusAsync(HttpStatusCode.Created);
        using var retry = await PostAsync("key-concurrent", new PlaceOrder(5, 50m));

        await retry.AssertStatusAsync(HttpStatusCode.Created);
        Assert.True(retry.Headers.Contains(IdempotencyHeaders.Replayed));
        Assert.Equal(new Committed(Orders: 1, Messages: 1, Records: 1, Nudges: 1), await CommittedAsync(orderId: 5));
    }

    [Fact]
    public async Task Persists_nothing_when_the_handler_fails_after_saving_and_lets_the_key_be_used_again()
    {
        using var failed = await PostAsync("key-failure", new PlaceOrder(6, 60m, IsFailingAfterSave: true));

        await failed.AssertStatusAsync(HttpStatusCode.InternalServerError);
        Assert.Equal(new Committed(Orders: 0, Messages: 0, Records: 0, Nudges: 0), await CommittedAsync(orderId: 6));

        using var retried = await PostAsync("key-failure", new PlaceOrder(6, 60m));

        await retried.AssertStatusAsync(HttpStatusCode.Created);
        Assert.Equal(new Committed(Orders: 1, Messages: 1, Records: 1, Nudges: 1), await CommittedAsync(orderId: 6));
    }

    private async Task<IResult> PlaceOrderAsync(
        PlaceOrder request,
        OrdersDbContext db,
        [FromKeyedServices(OrdersDbContext.Module)] IOutbox outbox,
        CancellationToken cancellationToken)
    {
        _probe.Run();
        db.Orders.Add(new OrderRow { Id = request.OrderId, Amount = request.Amount });
        outbox.Publish(
            new OrderPlacedIntegrationEvent(request.OrderId, request.Amount),
            request.OrderId.ToString(CultureInfo.InvariantCulture));
        await db.SaveChangesAsync(cancellationToken);
        _probe.SeenAfterSave = await CommittedAsync(request.OrderId);

        await _probe.WaitIfHeldAsync();
        if (request.IsFailingAfterSave)
            throw new InvalidOperationException("The handler failed after saving.");

        return TypedResults.Created($"/orders/{request.OrderId}", new { orderId = request.OrderId });
    }

    private async Task<HttpResponseMessage> PostAsync(string key, PlaceOrder order)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("/orders/", UriKind.Relative))
        {
            Content = JsonContent.Create(order)
        };
        return await _client.SendAsync(request.WithIdempotencyKey(key), Token);
    }

    // The database is reset before each test: whole-table counts are this test's rows.
    private async Task<Committed> CommittedAsync(long orderId) => new(
        await Sql.CountCommittedAsync(database.ConnectionString, "orders.Orders", "Id = @id", ("@id", orderId)),
        await Sql.CountCommittedAsync(
            database.ConnectionString,
            "orders.OutboxMessages",
            "PartitionKey = @key",
            ("@key", orderId.ToString(CultureInfo.InvariantCulture))),
        await Sql.CountCommittedAsync(database.ConnectionString, "orders.IdempotencyRecords"),
        _signal.Count);

    private sealed record Committed(
        int Orders,
        int Messages,
        int Records,
        int Nudges
    );

    /// <summary>
    /// Counts handler runs, keeps what the handler saw right after its save, and can hold it until released.
    /// </summary>
    private sealed class OrdersHandlerProbe
    {
        private readonly TaskCompletionSource _entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private TaskCompletionSource? _release;
        private int _runs;

        public int Runs => Volatile.Read(ref _runs);

        public Committed? SeenAfterSave { get; set; }

        public Task Entered => _entered.Task;

        public void Run() => Interlocked.Increment(ref _runs);

        public void Hold() => _release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => _release?.TrySetResult();

        public Task WaitIfHeldAsync()
        {
            _entered.TrySetResult();
            return _release?.Task ?? Task.CompletedTask;
        }
    }
}

/// <summary>Counts <see cref="IOutboxSignal.Notify"/> calls.</summary>
public sealed class CountingOutboxSignal : IOutboxSignal
{
    private int _count;

    public int Count => Volatile.Read(ref _count);

    public void Notify() => Interlocked.Increment(ref _count);
}

/// <summary>The request body of the create endpoint.</summary>
public sealed record PlaceOrder(long OrderId, decimal Amount, bool IsFailingAfterSave = false);
