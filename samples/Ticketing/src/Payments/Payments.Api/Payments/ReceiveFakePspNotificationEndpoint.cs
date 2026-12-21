using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.ProblemDetails;
using Payments.Application.Payments;
using Payments.Domain.Payments;

namespace Payments.Api.Payments;

/// <summary>
/// <c>POST /api/payments/webhooks/fake-psp</c>: the PSP's notification (webhook). Anonymous and without a tenant from
/// the request: the raw body must carry a valid, fresh HMAC signature (else 401, no detail); the tenant is the signed
/// merchant account. Applied once per event ID. Every authentic notification is acknowledged with 200, also one about
/// an unknown payment (logged), so the PSP stops retrying; a concurrent change is 409 (the PSP retries).
/// </summary>
public sealed partial class ReceiveFakePspNotificationEndpoint : IEndpoint
{
    /// <inheritdoc />
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/webhooks/fake-psp",
            async (
                HttpRequest request,
                [FromServices] IPaymentProvider provider,
                [FromServices] TenantSelection tenant,
                [FromServices] RecordProviderNotificationHandler handler,
                [FromServices] ILogger<ReceiveFakePspNotificationEndpoint> logger,
                CancellationToken cancellationToken) =>
            {
                using var reader = new StreamReader(request.Body, Encoding.UTF8);
                var body = await reader.ReadToEndAsync(cancellationToken);
                var notification = provider.ReadNotification(
                    body,
                    request.Headers[provider.SignatureHeader].FirstOrDefault());
                if (notification is null)
                {
                    LogRefused(logger);
                    return TypedResults.Unauthorized();
                }

                if (!await tenant.TrySelectAsync(notification.MerchantAccount, cancellationToken))
                {
                    LogUnknownPayment(logger, notification.EventId, notification.PaymentId.Value);
                    return TypedResults.Ok();
                }

                return await handler.HandleAsync(notification, cancellationToken).ToResult(outcome =>
                {
                    if (outcome == NotificationOutcome.UnknownPayment)
                        LogUnknownPayment(logger, notification.EventId, notification.PaymentId.Value);

                    return TypedResults.Ok();
                });
            })
           .WithName("ReceiveFakePspNotification")
           .WithSummary(
               "The FakePsp's signed notification that a session was paid or declined (webhook; HMAC-SHA256 over the "
               + "raw body).")
           .AllowAnonymous()
           .SkipTenantResolution()
           .Produces(StatusCodes.Status200OK)
           .ProducesProblem(StatusCodes.Status401Unauthorized)
           .ProducesProblem(StatusCodes.Status409Conflict);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Refused a FakePsp notification: missing, invalid or stale signature, or unreadable.")]
    private static partial void LogRefused(ILogger logger);

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "FakePsp notification {EventId} is about unknown payment {PaymentId}: acknowledged, ignored.")]
    private static partial void LogUnknownPayment(ILogger logger, string eventId, Guid paymentId);
}
