using System.Net;
using System.Text.Json;

namespace Banking.IntegrationTests.Fixtures;

public sealed class FakeSanctionsService : HttpMessageHandler
{
    public const string ListedMarker = "Sanctioned";

    public const string InternalFailure = "sanctions-db-01 refused login for svc_banking";

    private int _requests;

    public bool IsDown { get; set; }

    public int Requests => _requests;

    public bool IsIdempotencyKeySent { get; private set; }

    public string? ApiKey { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _requests);
        IsIdempotencyKeySent = request.Headers.Contains("Idempotency-Key");
        ApiKey = request.Headers.Authorization?.Parameter;
        if (IsDown)
            throw new InvalidOperationException(InternalFailure);   // not an HTTP failure: never retried

        using var body = await JsonDocument.ParseAsync(
            await request.Content!.ReadAsStreamAsync(cancellationToken),
            cancellationToken: cancellationToken);
        var name = body.RootElement.GetProperty("name").GetString() ?? string.Empty;
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new { isListed = name.Contains(ListedMarker, StringComparison.Ordinal) }),
        };
    }
}
