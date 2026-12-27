using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Endpoints;
using Moderato.Contracts;
using Moderato.Modularity;
using Moderato.Results;
using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.Mcp.Tests;

// A module whose tools answer in every way a tool can.
internal sealed class OrdersModule : IModule, IModuleWithMcp
{
    public const string Read = "orders.read";
    public const string Change = "orders.change";
    public const string Delete = "orders.delete";

    public string Name => "orders";

    public void Install(IServiceCollection services, IConfiguration configuration) => services
        .AddStronglyTypedValues(TestsStronglyTypedValues.Catalog)
        .AddPermissions(Read, Change, Delete);

    public void AddMcp(McpModuleBuilder mcp) => mcp.AddTools<OrderTools>().AddResources<OrderDocuments>();
}

[StronglyTypedId(GuidKind.V7)]
public readonly partial record struct OrderId(Guid Value);

public sealed record Order(OrderId Id, string Customer, int Lines);

public sealed record FindOrdersQuery : PageRequest
{
    [Description("Part of the name.")]
    public string? Customer { get; init; }
}

public sealed record PlaceOrder
{
    [MaxLength(5)]
    public required string Customer { get; init; }

    public required IReadOnlyList<OrderLine> Lines { get; init; }
}

public sealed record OrderLine
{
    public required string Product { get; init; }

    [Range(1, 10)]
    public required int Count { get; init; }
}

public sealed record OrderUnknown() : NotFoundError("orders.unknown");

public sealed record OrderSent() : StateConflictError("orders.sent");

public sealed record TooManyOrders() : RuleViolationError("orders.too-many");

public sealed record CustomerBlocked() : InvalidReferenceError("orders.customer-blocked");

public sealed record CustomerInvalid() : InvalidError("orders.customer-invalid");

public union PlaceOrderError(CustomerInvalid, CustomerBlocked, TooManyOrders);

[McpServerToolType]
public sealed class OrderTools
{
    public static readonly OrderId Known = OrderId.From(Guid.Parse("0193b000-0000-7000-8000-000000000001"));

    [McpServerTool]
    [Authorize(Policy = OrdersModule.Read)]
    public static Task<PagedResult<Order>> FindOrders(FindOrdersQuery query) =>
        Task.FromResult(PagedResult.Create(
            Enumerable.Range((query.Page - 1) * query.PageSize, query.PageSize)
                .Select(number => new Order(Known, query.Customer ?? "Zoë", number))
                .ToList(),
            query.Page,
            query.PageSize,
            totalItems: 60));

    [McpServerTool]
    [Authorize(Policy = OrdersModule.Read)]
    public static Task<Result<Order, OrderUnknown>> GetOrder(OrderId orderId) =>
        Task.FromResult<Result<Order, OrderUnknown>>(
            orderId == Known ? new Order(Known, "Ada", 2) : new OrderUnknown());

    [McpServerTool]
    [Authorize(Policy = OrdersModule.Change)]
    public static Task<Result<Order, PlaceOrderError>> PlaceOrder(PlaceOrder order) =>
        Decide(order).WithArgument(error => error is CustomerInvalid ? "order.customer" : null);

    [McpServerTool]
    [Authorize(Policy = OrdersModule.Delete)]
    public static Result<OrderSent> DeleteOrder(OrderId orderId) =>
        orderId == Known ? Moderato.Results.Result.Ok() : new OrderSent();

    [McpServerTool(ReadOnly = true)]
    [Authorize(Policy = OrdersModule.Change)]
    public static string PreviewOrder([Range(1, 3)] int copies = 1) => $"{copies} copies";

    [McpServerTool]
    [Authorize(Policy = Permissions.AccountsRead)]
    public static async Task<string> ExportOrders(
        IProgress<ProgressNotificationValue> progress,
        CancellationToken cancellationToken)
    {
        progress.Report(new ProgressNotificationValue { Progress = 1, Total = 2, Message = "Reading" });
        await Task.Yield();
        cancellationToken.ThrowIfCancellationRequested();
        progress.Report(new ProgressNotificationValue { Progress = 2, Total = 2, Message = "Writing" });
        return "exported";
    }

    [McpServerTool]
    [Authorize(Policy = OrdersModule.Change)]
    public static string AddNote(string note) => note;

    private static Task<Result<Order, PlaceOrderError>> Decide(PlaceOrder order) =>
        Task.FromResult<Result<Order, PlaceOrderError>>(order.Customer switch
        {
            "?" => new CustomerInvalid(),
            "Bob" => new CustomerBlocked(),
            "Cleo" => new TooManyOrders(),
            _ => new Order(Known, order.Customer, order.Lines.Count),
        });
}

[McpServerResourceType]
public sealed class OrderDocuments
{
    [McpServerResource(UriTemplate = "orders://{orderId}/receipt", MimeType = "text/plain")]
    [Authorize(Policy = OrdersModule.Read)]
    public static Task<string> Receipt(OrderId orderId) => Find(orderId).ToResource();

    private static Task<Result<string, OrderUnknown>> Find(OrderId orderId) =>
        Task.FromResult<Result<string, OrderUnknown>>(
            orderId == OrderTools.Known ? "Receipt of Ada" : new OrderUnknown());
}
