using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Payments.IntegrationTests.Fixtures;

public sealed class FakePspServer : HttpMessageHandler
{
    private readonly ConcurrentDictionary<string, PspSession> _sessionsByKey = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, string> _refundsByKey = new(StringComparer.Ordinal);
    private readonly ConcurrentQueue<PspCall> _calls = new();
    public IReadOnlyList<PspCall> Calls => [.. _calls];

    public PspSession SessionOf(Guid paymentId) =>
        _sessionsByKey.Values.SingleOrDefault(
            s => s.Reference == paymentId.ToString()) ?? throw new InvalidOperationException(
                $"No session for payment {paymentId}.");

    public bool HasSession(Guid paymentId) => _sessionsByKey.Values.Any(s => s.Reference == paymentId.ToString());
    public void Complete(Guid paymentId, string status = "paid") => SessionOf(paymentId).Status = status;

    public IReadOnlyList<PspCall> CallsTo(string pathSuffix) =>
        [.. Calls.Where(call => call.Path.EndsWith(pathSuffix, StringComparison.Ordinal))];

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

    protected override void Dispose(bool disposing) => base.Dispose(false);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath.TrimStart('/');
        var key = request.Headers.TryGetValues("Idempotency-Key", out var keys)
            ? keys.Single().Trim('"')
            : null;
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

public sealed record PspSession(
    string Id,
    string Reference,
    string MerchantAccount,
    int AmountInCents
)
{
    public string Status { get; set; } = "open";
}

public sealed record PspCall(
    string Method,
    string Path,
    string? IdempotencyKey,
    string? Body
);
public sealed record SignedNotification(string Body, string Signature);
