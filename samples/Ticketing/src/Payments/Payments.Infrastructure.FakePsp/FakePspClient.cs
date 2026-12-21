using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Moderato.Http;
using Moderato.MultiTenancy.Abstractions;
using Payments.Domain.Payments;
using Payments.Domain.Shared.Payments;

namespace Payments.Infrastructure.FakePsp;

/// <summary>
/// <see cref="IPaymentProvider"/> over the FakePsp's HTTP API: sessions (<c>POST sessions</c>, idempotency key =
/// payment ID), cancellation (<c>POST sessions/{id}/cancel</c>, 409 = completed), refunds (<c>POST
/// sessions/{id}/refunds</c>, key <c>refund-&lt;payment ID&gt;</c>) and the signed notifications. The tenant is the
/// session's merchant account. The HTTP pipeline (timeouts, retries of keyed POSTs, circuit breaker) comes from
/// <c>AddModeratoHttpClient</c>.
/// </summary>
/// <param name="http">The client (<c>Moderato:Http:Clients:fake-psp</c>).</param>
/// <param name="tenant">The tenant the call runs in: the merchant account.</param>
/// <param name="options">The webhook secret and tolerance.</param>
/// <param name="time">The clock (signature age).</param>
public sealed class FakePspClient(
    HttpClient http,
    ITenantContext tenant,
    IOptions<FakePspOptions> options,
    TimeProvider time
) : IPaymentProvider
{
    /// <summary>The name of the client: its settings live under <c>Moderato:Http:Clients:fake-psp</c>.</summary>
    public const string ClientName = "fake-psp";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <inheritdoc />
    public string SignatureHeader => FakePspWebhookSignature.Header;

    /// <inheritdoc />
    public async Task<PaymentSession> OpenSessionAsync(Payment payment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payment);
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri("sessions", UriKind.Relative))
        {
            Content = JsonContent.Create(new FakePspSessionRequest(
                payment.Id.ToString(),
                tenant.RequiredTenantId.Value,
                payment.AmountInCents,
                payment.Currency,
                $"Order {payment.OrderId}"), options: Json),
        };
        request.WithIdempotencyKey(payment.Id.ToString());
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<FakePspSessionResponse>(Json, cancellationToken)
            ?? throw new InvalidOperationException("The PSP answered a session without a body.");
        return new PaymentSession(session.Id, session.Url);
    }

    /// <inheritdoc />
    public async Task<SessionCancellation> CancelSessionAsync(Payment payment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payment);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri($"sessions/{Uri.EscapeDataString(SessionOf(payment))}/cancel", UriKind.Relative))
;
        request.WithIdempotencyKey($"cancel-{payment.Id}");
        using var response = await http.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Conflict)
            return SessionCancellation.AlreadyCompleted;

        if (response.StatusCode == HttpStatusCode.NotFound)
            return SessionCancellation.Cancelled;   // nothing left to pay at the PSP

        response.EnsureSuccessStatusCode();
        return SessionCancellation.Cancelled;
    }

    /// <inheritdoc />
    public async Task<string> RefundAsync(Payment payment, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(payment);
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            new Uri($"sessions/{Uri.EscapeDataString(SessionOf(payment))}/refunds", UriKind.Relative))
        {
            Content = JsonContent.Create(new FakePspRefundRequest(payment.AmountInCents), options: Json),
        };
        request.WithIdempotencyKey($"refund-{payment.Id}");
        using var response = await http.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        var refund = await response.Content.ReadFromJsonAsync<FakePspRefundResponse>(Json, cancellationToken)
            ?? throw new InvalidOperationException("The PSP answered a refund without a body.");
        return refund.Id;
    }

    /// <inheritdoc />
    public ProviderNotification? ReadNotification(string body, string? signature)
    {
        ArgumentNullException.ThrowIfNull(body);
        var settings = options.Value;
        if (!FakePspWebhookSignature.IsValid(
            settings.WebhookSecret,
            body,
            signature,
            time.GetUtcNow(),
            settings.SignatureTolerance))
            return null;

        FakePspNotification? notification;
        try
        {
            notification = JsonSerializer.Deserialize<FakePspNotification>(body, Json);
        }
        catch (JsonException)
        {
            return null;
        }

        if (notification is not { Id: { Length: > 0 } id, MerchantAccount: { Length: > 0 } account }
            || !Guid.TryParse(notification.Reference, out var paymentId))
            return null;

        ProviderNotificationKind? kind = notification.Type switch
        {
            "session.paid" => ProviderNotificationKind.Succeeded,
            "session.declined" => ProviderNotificationKind.Failed,
            _ => null,
        };
        return kind is { } known
            ? new ProviderNotification(id, account, new PaymentId(paymentId), known, notification.Reason)
            : null;
    }

    private static string SessionOf(Payment payment) =>
        payment.ProviderReference ?? throw new InvalidOperationException(
            $"Payment {payment.Id} has no session at the PSP.");
}
