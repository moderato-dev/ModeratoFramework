using Catalog.Application.Contracts.Performances.Events;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.Contracts;
using Moderato.Jobs;
using Moderato.Jobs.Abstractions;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.Identity.Contracts.Events;
using Moderato.Results;
using Moderato.Settings;
using Moderato.Settings.Abstractions;
using Moderato.StronglyTypedValues;
using Payments.Application.Contracts.Payments.Events;
using Reservations.Api.DiscountCodes;
using Reservations.Api.Orders;
using Reservations.Api.Seatings;
using Reservations.Application.Contracts.DiscountCodes.Events;
using Reservations.Application.Contracts.Orders.Events;
using Reservations.Application.Contracts;
using Reservations.Application.Contracts.Orders.Queries;
using Reservations.Application.Contracts.Orders.Responses;
using Reservations.Application.DiscountCodes;
using Reservations.Application.DiscountCodes.EventHandlers;
using Reservations.Application.Orders;
using Reservations.Application.Orders.EventHandlers;
using Reservations.Application.Orders.Jobs;
using Reservations.Application.Seatings;
using Reservations.Application.Seatings.EventHandlers;
using Reservations.Application.Seatings.Jobs;
using Reservations.Domain.Orders.Events;
using Reservations.Domain.Shared.Orders.Errors;
using Reservations.Domain.Shared;
using Reservations.Infrastructure.Database;

namespace Reservations.Module;

public sealed class ReservationsModule : IModule, IModuleWithEndpoints
{
    private const string TimeZone = "Europe/Brussels";
    private static readonly TimeSpan PriceLevelInterval = TimeSpan.FromMinutes(5);
    public string Name => ReservationsNames.Module;

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddStronglyTypedValues(ReservationsStronglyTypedValues.Catalog);
        services.AddPermissions(ReservationsPermissions.All);
        services.AddScoped<IAuthorizationHandler, OrderAuthorizationHandler>();
        services.AddModeratoLocalization(
            localization => localization.AddResources(
                ReservationsMessages.Assembly,
                ReservationsMessages.GetParameters));
        services.AddAuditPolicy(Name, AuditLevel.Full, audit => audit
            .Entity("seating", AuditLevel.Full, seating => seating.Ignore("seats"))   // the order lines name the seats
            .Entity("order", AuditLevel.Full, order => order.ExcludeValue("buyerEmail").ExcludeValue("buyerName"))
            .Entity("discount-code", AuditLevel.Full));

        services.AddSettings<OrderSettings>(OrderSettings.Section, settings => settings
            .Setting(s => s.MaxSeatsPerOrder, SettingLayer.Platform, SettingLayer.Tenant)
            .Limit(s => s.MaxSeatsPerOrder, SettingLimit.Range(1, OrderSettings.HighestMaxSeatsPerOrder))
            .ChangedWith(SettingLayer.Platform, ReservationsPermissions.SettingsManagePlatform)
            .ChangedWith(SettingLayer.Tenant, ReservationsPermissions.SettingsManageTenant));

        services.AddReservationsDatabase(configuration);

        services.AddScoped<CatalogPriceLists>();
        services.AddScoped<CatalogTitles>();
        services.AddScoped<GetSeatMapHandler>();
        services.AddScoped<PlaceOrderHandler>();
        services.AddScoped<GetOrderHandler>();
        services.AddScoped<ApplyDiscountCodeHandler>();
        services.AddScoped<RemoveDiscountCodeHandler>();
        services.AddScoped<RequestCheckoutHandler>();
        services.AddScoped<CancelOrderHandler>();
        services.AddScoped<GetOrderSettingsHandler>();
        services.AddScoped<GetPlatformOrderSettingsHandler>();
        services.AddScoped<ChangeOrderSettingsHandler>();
        services.AddScoped<ChangePlatformOrderSettingsHandler>();
        services.AddScoped<CountTenantsToCorrectHandler>();
        services.AddScoped<FindOrdersHandler>();
        services.AddScoped<CreateDiscountCodeHandler>();
        services.AddScoped<DeactivateDiscountCodeHandler>();
        services.AddScoped<FindDiscountCodesHandler>();
        services.AddScoped<GetDiscountCodeHandler>();
        services.AddScoped<MarkOrderPaid>();
        services.AddScoped<CancelOrderAfterFailedPayment>();
        // for other modules
        services.AddScoped<
            IQueryHandler<GetPayableOrderQuery, Result<PayableOrder, OrderErrors.NotFound>>,
            GetPayableOrderHandler>();

        services.AddMessaging(Name, messaging => messaging
            .Publishes<OrderPlacedIntegrationEvent>()
            .Publishes<OrderCheckoutRequestedIntegrationEvent>()
            .Publishes<OrderCancelledIntegrationEvent>()
            .Publishes<OrderExpiredIntegrationEvent>()
            .Publishes<OrderPaidIntegrationEvent>()
            .Publishes<OrderPaymentRejectedIntegrationEvent>()
            .Publishes<DiscountCodeUsedIntegrationEvent>()
            .Handles<OrderPlaced, PublishOrderPlaced>()
            .Handles<OrderCheckoutRequested, PublishOrderCheckoutRequested>()
            .Handles<OrderCancelled, PublishOrderCancelled>()
            .Handles<OrderExpired, PublishOrderExpired>()
            .Handles<OrderPaid, PublishOrderPaid>()
            .Handles<OrderPaymentRejected, PublishOrderPaymentRejected>()
            .Handles<DiscountCodeUsed, PublishDiscountCodeUsed>()
            // Catalog's performances
            .On<PerformancePutOnSaleIntegrationEvent>().HandleWith<OpenSeatingForPerformance>()
            .On<PerformanceCancelledIntegrationEvent>().HandleWith<CloseSalesForCancelledPerformance>()
            .On<PerformanceCompletedIntegrationEvent>().HandleWith<CloseSalesForCompletedPerformance>()
            // Payments' payments
            .On<PaymentSucceededIntegrationEvent>().HandleWith<RecordSucceededPayment>()
            .On<PaymentFailedIntegrationEvent>().HandleWith<RecordFailedPayment>()
            // The app users of the identity module
            .On<AppUserRolesChangedIntegrationEvent>().HandleWith<CancelOrdersOfCustomerWithoutRoles>()
            // Its own events: the effects on the other aggregates, each in its own transaction
            .On<OrderPlacedIntegrationEvent>().ScheduleTimeout<ExpireHoldJob, ExpireHoldArgs>(
                e => new(e.OrderId),
                e => e.ExpiresAt,
                e => e.OrderId)
            .On<OrderCancelledIntegrationEvent>().HandleWith<ReleaseOrderSeats>()
            .On<OrderExpiredIntegrationEvent>().HandleWith<ReleaseOrderSeats>()
            .On<OrderPaidIntegrationEvent>().HandleWith<SellOrderSeats>()
            .On<DiscountCodeUsedIntegrationEvent>().HandleWith<RedeemDiscountCodeForOrder>()
            .UseReservationsDatabase());

        services.AddJobs(Name, jobs => jobs
            .AddJob<ExpireHoldJob>()
            .AddJob<CancelOrderJob>()
            .AddJob<RecalculatePriceLevelsJob>()
            .AddRecurring(RecalculatePriceLevelsJob.Name, new RecalculatePriceLevelsArgs(),
                JobSchedule.Every(PriceLevelInterval), TimeZone, RecurringScope.PerTenant));
    }

    public void MapEndpoints(IEndpointRouteBuilder app) => app
        .Map<GetSeatMapEndpoint>()
        .Map<PlaceOrderEndpoint>()
        .Map<GetOrderEndpoint>()
        .Map<ApplyDiscountCodeEndpoint>()
        .Map<RemoveDiscountCodeEndpoint>()
        .Map<RequestCheckoutEndpoint>()
        .Map<CancelOrderEndpoint>()
        .Map<FindOrdersEndpoint>()
        .Map<GetOrderSettingsEndpoint>()
        .Map<GetPlatformOrderSettingsEndpoint>()
        .Map<ChangeOrderSettingsEndpoint>()
        .Map<ChangePlatformOrderSettingsEndpoint>()
        .Map<CountTenantsToCorrectEndpoint>()
        .Map<CreateDiscountCodeEndpoint>()
        .Map<DeactivateDiscountCodeEndpoint>()
        .Map<FindDiscountCodesEndpoint>()
        .Map<GetDiscountCodeEndpoint>();
}
