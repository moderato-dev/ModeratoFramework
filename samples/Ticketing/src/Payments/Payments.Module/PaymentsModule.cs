using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.StronglyTypedValues;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;
using Payments.Api.Payments.FindPayments;
using Payments.Api.Payments.GetPaymentForOrder;
using Payments.Api.Payments.ReceiveFakePspNotification;
using Payments.Api.Payments.RefundPayment;
using Payments.Application.Contracts;
using Payments.Application.Contracts.Payments;
using Payments.Application.Payments;
using Payments.Application.Payments.CancelPayment;
using Payments.Application.Payments.FindPayments;
using Payments.Application.Payments.GetPayment;
using Payments.Application.Payments.OpenSession;
using Payments.Application.Payments.RecordNotification;
using Payments.Application.Payments.RefundPayment;
using Payments.Application.Payments.StartPayment;
using Payments.Domain.Payments;
using Payments.Domain.Shared;
using Payments.Infrastructure.Database;
using Payments.Infrastructure.FakePsp;
using Reservations.Application.Contracts.Orders;

namespace Payments.Module;

/// <summary>
/// The Payments module: one payment per order, paid at the PSP (FakePsp adapter), with its webhook, refunds and the back office.
/// Host: <c>builder.AddModule&lt;PaymentsModule&gt;()</c>.
/// </summary>
public sealed class PaymentsModule : IModule, IModuleWithEndpoints
{
    /// <inheritdoc />
    public string Name => PaymentsNames.Module;

    /// <inheritdoc />
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        services.AddStronglyTypedValues(PaymentsStronglyTypedValues.Catalog);
        services.AddPermissions(PaymentsPermissions.All);
        services.AddScoped<IAuthorizationHandler, PaymentAuthorizationHandler>();
        services.AddModeratoLocalization(localization => localization.AddResources(PaymentsMessages.Assembly, PaymentsMessages.GetParameters));
        services.AddAuditPolicy(Name, AuditLevel.Full, audit => audit.Entity("payment", AuditLevel.Full));

        services.AddPaymentsDatabase(configuration);
        services.AddFakePsp();

        services.AddScoped<GetPaymentForOrderHandler>();
        services.AddScoped<FindPaymentsHandler>();
        services.AddScoped<RefundPaymentHandler>();
        services.AddScoped<RecordProviderNotificationHandler>();
        services.AddScoped<PendingPaymentCancellation>();

        services.AddMessaging(Name, messaging => messaging
            .Publishes<PaymentSucceededIntegrationEvent>()
            .Publishes<PaymentFailedIntegrationEvent>()
            .Publishes<PaymentRefundedIntegrationEvent>()
            .Publishes<PaymentStartedIntegrationEvent>()
            .Publishes<RefundRequestedIntegrationEvent>()
            .Handles<PaymentStarted, PublishPaymentStarted>()
            .Handles<PaymentSucceeded, PublishPaymentSucceeded>()
            .Handles<PaymentFailed, PublishPaymentFailed>()
            .Handles<RefundRequested, PublishRefundRequested>()
            .Handles<PaymentRefunded, PublishPaymentRefunded>()
            // Reservations' orders
            .On<OrderCheckoutRequestedIntegrationEvent>().HandleWith<StartPaymentForCheckout>()
            .On<OrderExpiredIntegrationEvent>().HandleWith<CancelPaymentForExpiredOrder>()
            .On<OrderCancelledIntegrationEvent>().HandleWith<SettlePaymentForCancelledOrder>()
            .On<OrderPaymentRejectedIntegrationEvent>().HandleWith<RefundRejectedPayment>()
            // Its own events: the PSP calls, each after the commit that asked for it
            .On<PaymentStartedIntegrationEvent>().HandleWith<OpenPaymentSession>()
            .On<RefundRequestedIntegrationEvent>().HandleWith<RefundAtProvider>()
            .UsePaymentsDatabase());
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app) => app
        .Map<GetPaymentForOrderEndpoint>()
        .Map<FindPaymentsEndpoint>()
        .Map<RefundPaymentEndpoint>()
        .Map<ReceiveFakePspNotificationEndpoint>();
}
