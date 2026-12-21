using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Payments.IntegrationTests.Fixtures;

/// <summary>
/// The FakePsp's HTTP API in memory, behind the real adapter (the network is replaced, not the client): sessions keyed
/// by the <c>Idempotency-Key</c>, cancellation (409 once the buyer completed the session), refunds keyed too. It
/// records every call and signs notifications the way the PSP does (HMAC-SHA256 over <c>"&lt;t&gt;.&lt;body&gt;"</c>),
/// independently of the adapter's code. Shared by a test class: tests use their own payments.
/// </summary>
public sealed class FakePspServer : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, PspSession> _sessionsByKey = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, string> _refundsByKey = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<PspCall> _calls = new();

    /// <summary>Every call the adapter made, in order.</summary>
    public IReadOnlyList<PspCall> Calls => [.. _calls];

    /// <summary>The session opened for a payment (its reference).</summary>
    public PspSession SessionOf(Guid paymentId) =>
        _sessionsByKey.Values.SingleOrDefault(
            s => s.Reference == paymentId.ToString()) ?? throw new InvalidOperationException(
                $"No session for payment {paymentId}.");

    /// <summary>Whether a session was opened for the payment.</summary>
    public bool HasSession(Guid paymentId) => _sessionsByKey.Values.Any(s => s.Reference == paymentId.ToString());

    /// <summary>The buyer paid (or was declined) on the PSP's page: the session can no longer be cancelled.</summary>
    public void Complete(Guid paymentId, string status = "paid") => SessionOf(paymentId).Status = status;

    /// <summary>
    /// The calls whose path ends with <paramref name="pathSuffix"/> (e.g. <c>sessions</c>, <c>/refunds</c>).
    /// </summary>
    public IReadOnlyList<PspCall> CallsTo(string pathSuffix) =>
        [.. Calls.Where(call => call.Path.EndsWith(pathSuffix, StringComparison.Ordinal))];

    /// <summary>A signed notification about the payment's session, as the PSP would POST it.</summary>
    public static SignedNotification Notification(
        string secret,
        Guid paymentId,
        string merchantAccount,
        DateTimeOffset signedAt,
        string type = "session.paid",
        string? eventId = null,
        string? reason = null)
    {
        var body = JsonSerializer.Serialize(new JsonObject
        {
            ["id"] = eventId ?? $"evt_{Guid.NewGuid():N}",
            ["type"] = type,
            ["merchantAccount"] = merchantAccount,
            ["sessionId"] = $"sess_{paymentId:N}",
            ["reference"] = paymentId.ToString(),
            ["reason"] = reason,
        });
        var t = signedAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var v1 = Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{t}.{body}")));
        return new SignedNotification(body, $"t={t},v1={v1}");
    }

    /// <summary>
    /// Kept alive for the whole test class: the client factory's handler rotation must not dispose it.
    /// </summary>
    protected override void Dispose(bool disposing) => base.Dispose(false);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimStart('/');
        var key = request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null;
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
        _calls.Enqueue(new PspCall(request.Method.Method, path, key, body));
        var segments = path.Split('/');
        return (request.Method.Method, segments) switch
        {
            ("POST", ["sessions"]) => OpenSession(key!, JsonNode.Parse(body!)!),
            ("POST", ["sessions", var id, "cancel"]) => Cancel(id),
            ("POST", ["sessions", var id, "refunds"]) => Refund(id, key!),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound),
        };
    }

    private HttpResponseMessage OpenSession(string key, JsonNode body)
    {
        var session = _sessionsByKey.GetOrAdd(key, _ => new PspSession(
            $"sess_{Guid.Parse((string)body["reference"]!):N}",
            (string)body["reference"]!,
            (string)body["merchantAccount"]!,
            (int)body["amountInCents"]!));
        return Json(HttpStatusCode.OK, new { id = session.Id, url = $"https://psp.test/sessions/{session.Id}" });
    }

    private HttpResponseMessage Cancel(string id)
    {
        var session = _sessionsByKey.Values.SingleOrDefault(s => s.Id == id);
        if (session is null)
            return new HttpResponseMessage(HttpStatusCode.NotFound);

        if (session.Status is "paid" or "declined")
            return Json(HttpStatusCode.Conflict, new { status = session.Status });

        session.Status = "cancelled";
        return Json(HttpStatusCode.OK, new { status = session.Status });
    }

    private HttpResponseMessage Refund(string id, string key)
    {
        if (_sessionsByKey.Values.All(s => s.Id != id))
            return new HttpResponseMessage(HttpStatusCode.NotFound);

        return Json(HttpStatusCode.OK, new { id = _refundsByKey.GetOrAdd(key, _ => $"re_{Guid.NewGuid():N}") });
    }

    private static HttpResponseMessage Json(HttpStatusCode status, object body) =>
        new(status) { Content = JsonContent.Create(body) };
}

/// <summary>A session at the PSP: open, then paid, declined or cancelled.</summary>
public sealed record PspSession(string Id, string Reference, string MerchantAccount, int AmountInCents)
{
    public string Status { get; set; } = "open";
}

/// <summary>A call the adapter made to the PSP.</summary>
public sealed record PspCall(string Method, string Path, string? IdempotencyKey, string? Body);

/// <summary>A notification body and its signature header.</summary>
public sealed record SignedNotification(string Body, string Signature);
