using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Performances;
using Payments.Application.Contracts;
using Payments.Application.Contracts.Payments;
using Reservations.Api;
using Reservations.Api.DiscountCodes.CreateDiscountCode;
using Reservations.Api.DiscountCodes.DeactivateDiscountCode;
using Reservations.Api.DiscountCodes.FindDiscountCodes;
using Reservations.Api.Orders.ApplyDiscountCode;
using Reservations.Api.Orders.CancelOrder;
using Reservations.Api.Orders.FindOrders;
using Reservations.Api.Orders.GetOrder;
using Reservations.Api.Orders.PlaceOrder;
using Reservations.Api.Orders.RemoveDiscountCode;
using Reservations.Api.Orders.RequestCheckout;
using Reservations.Api.Seatings.GetSeatMap;
using Reservations.Application.Contracts;
using Reservations.Application.Contracts.DiscountCodes;
using Reservations.Application.Contracts.Orders;
using Reservations.Application.DiscountCodes.CreateDiscountCode;
using Reservations.Application.DiscountCodes.DeactivateDiscountCode;
using Reservations.Application.DiscountCodes.FindDiscountCodes;
using Reservations.Application.DiscountCodes.RedeemDiscountCode;
using Reservations.Application.Orders.ApplyDiscountCode;
using Reservations.Application.Orders.CancelOrder;
using Reservations.Application.Orders.ExpireHold;
using Reservations.Application.Orders.FindOrders;
using Reservations.Application.Orders.GetOrder;
using Reservations.Application.Orders.GetPayableOrder;
using Reservations.Application.Orders.PlaceOrder;
using Reservations.Application.Orders.RecordPayment;
using Reservations.Application.Orders.RemoveDiscountCode;
using Reservations.Application.Orders.RequestCheckout;
using Reservations.Application.Seatings;
using Reservations.Application.Seatings.CloseSales;
using Reservations.Application.Seatings.GetSeatMap;
using Reservations.Application.Seatings.OpenSeating;
using Reservations.Application.Seatings.RecalculatePriceLevels;
using Reservations.Application.Seatings.ReleaseSeats;
using Reservations.Application.Seatings.SellSeats;
using Reservations.Domain.Orders;
using Reservations.Domain.Shared;
using Reservations.Infrastructure.Database;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Ids;
using Moderato.Jobs;
using Moderato.Jobs.Abstractions;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;

namespace Reservations.Module;

/// <summary>
/// The Reservations module: seatings, orders and discount codes. Host: <c>builder.AddModule&lt;ReservationsModule&gt;()</c>.
/// Payments' succeeded and failed payments mark the order paid or cancel it (see the module README).
/// </summary>
public sealed class ReservationsModule : IModule, IModuleWithEndpoints
{
    /// <summary>The organisers' time zone (IANA).</summary>
    private const string TimeZone = "Europe/Brussels";

    /// <summary>How often price levels follow demand.</summary>
    private static readonly TimeSpan PriceLevelInterval = TimeSpan.FromMinutes(5);

    /// <inheritdoc />
    public string Name => ReservationsNames.Module;

    /// <inheritdoc />
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddIds(ReservationsIds.Catalog);
        services.AddPermissions(ReservationsPermissions.All);
        services.AddReservationsPolicies();
        services.AddModeratoLocalization(localization => localization.AddResources(ReservationsMessages.Assembly, ReservationsMessages.GetParameters));
        services.AddAuditPolicy(Name, AuditLevel.Full, audit => audit
            .Entity("seating", AuditLevel.Full)
            .Entity("order", AuditLevel.Full, order => order.ExcludeValue("buyerEmail").ExcludeValue("buyerName"))
            .Entity("discount-code", AuditLevel.Full));

        services.AddReservationsDatabase(configuration);

        services.AddScoped<CatalogPriceLists>();
        services.AddScoped<GetSeatMapHandler>();
        services.AddScoped<PlaceOrderHandler>();
        services.AddScoped<GetOrderHandler>();
        services.AddScoped<ApplyDiscountCodeHandler>();
        services.AddScoped<RemoveDiscountCodeHandler>();
        services.AddScoped<RequestCheckoutHandler>();
        services.AddScoped<CancelOrderHandler>();
        services.AddScoped<FindOrdersHandler>();
        services.AddScoped<CreateDiscountCodeHandler>();
        services.AddScoped<DeactivateDiscountCodeHandler>();
        services.AddScoped<FindDiscountCodesHandler>();
        services.AddScoped<MarkOrderPaid>();
        services.AddScoped<CancelOrderAfterFailedPayment>();
        services.AddScoped<IPayableOrders, PayableOrders>();    // the synchronous contract for Payments

        services.AddMessaging(Name, messaging => messaging
            .Publishes<OrderPlacedIntegrationEvent>(ReservationsMessageTypes.OrderPlaced)
            .Publishes<OrderCheckoutRequestedIntegrationEvent>(ReservationsMessageTypes.OrderCheckoutRequested)
            .Publishes<OrderCancelledIntegrationEvent>(ReservationsMessageTypes.OrderCancelled)
            .Publishes<OrderExpiredIntegrationEvent>(ReservationsMessageTypes.OrderExpired)
            .Publishes<OrderPaidIntegrationEvent>(ReservationsMessageTypes.OrderPaid)
            .Publishes<OrderPaymentRejectedIntegrationEvent>(ReservationsMessageTypes.OrderPaymentRejected)
            .Publishes<DiscountCodeUsedIntegrationEvent>(ReservationsMessageTypes.DiscountCodeUsed)
            .Handles<OrderPlaced, PublishOrderPlaced>()
            .Handles<OrderCheckoutRequested, PublishOrderCheckoutRequested>()
            .Handles<OrderCancelled, PublishOrderCancelled>()
            .Handles<OrderExpired, PublishOrderExpired>()
            .Handles<OrderPaid, PublishOrderPaid>()
            .Handles<OrderPaymentRejected, PublishOrderPaymentRejected>()
            .Handles<DiscountCodeUsed, PublishDiscountCodeUsed>()
            // Catalog's performances
            .Subscribes<PerformancePutOnSaleIntegrationEvent, OpenSeatingForPerformance>(CatalogMessageTypes.PerformancePutOnSale)
            .Subscribes<PerformanceCancelledIntegrationEvent, CloseSalesForCancelledPerformance>(CatalogMessageTypes.PerformanceCancelled)
            .Subscribes<PerformanceCompletedIntegrationEvent, CloseSalesForCompletedPerformance>(CatalogMessageTypes.PerformanceCompleted)
            // Payments' payments
            .Subscribes<PaymentSucceededIntegrationEvent, RecordSucceededPayment>(PaymentsMessageTypes.PaymentSucceeded)
            .Subscribes<PaymentFailedIntegrationEvent, RecordFailedPayment>(PaymentsMessageTypes.PaymentFailed)
            // Its own events: the effects on the other aggregates, each in its own transaction
            .Subscribes<OrderPlacedIntegrationEvent, ScheduleHoldExpiry>(ReservationsMessageTypes.OrderPlaced)
            .Subscribes<OrderCancelledIntegrationEvent, ReleaseOrderSeats>(ReservationsMessageTypes.OrderCancelled)
            .Subscribes<OrderExpiredIntegrationEvent, ReleaseOrderSeats>(ReservationsMessageTypes.OrderExpired)
            .Subscribes<OrderPaidIntegrationEvent, SellOrderSeats>(ReservationsMessageTypes.OrderPaid)
            .Subscribes<DiscountCodeUsedIntegrationEvent, RedeemDiscountCodeForOrder>(ReservationsMessageTypes.DiscountCodeUsed)
            .UseReservationsDatabase());

        services.AddJobs(Name, jobs => jobs
            .AddJob<ExpireHoldJob, ExpireHoldArgs>(ExpireHoldJob.Name)
            .AddJob<CancelOrderJob, CancelOrderArgs>(CancelOrderJob.Name)
            .AddJob<RecalculatePriceLevelsJob, RecalculatePriceLevelsArgs>(RecalculatePriceLevelsJob.Name)
            .AddRecurring(RecalculatePriceLevelsJob.Name, new RecalculatePriceLevelsArgs(),
                JobSchedule.Every(PriceLevelInterval), TimeZone, RecurringScope.PerTenant));
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app) => app
        .Map<GetSeatMapEndpoint>()
        .Map<PlaceOrderEndpoint>()
        .Map<GetOrderEndpoint>()
        .Map<ApplyDiscountCodeEndpoint>()
        .Map<RemoveDiscountCodeEndpoint>()
        .Map<RequestCheckoutEndpoint>()
        .Map<CancelOrderEndpoint>()
        .Map<FindOrdersEndpoint>()
        .Map<CreateDiscountCodeEndpoint>()
        .Map<DeactivateDiscountCodeEndpoint>()
        .Map<FindDiscountCodesEndpoint>();
}
