using System.Net;
using System.Text.Json;

namespace Banking.IntegrationTests.Fixtures;

/// <summary>
/// The sanctions screening service, faked at the HTTP level: the real adapter (<c>Banking.Infrastructure.Sanctions</c>)
/// and the Moderato HTTP pipeline run. Names containing <see cref="ListedMarker"/> are listed; <see cref="IsDown"/>
/// makes it fail.
/// </summary>
public sealed class FakeSanctionsService : HttpMessageHandler
{
    public const string ListedMarker = "Sanctioned";

    public const string SecretFailure = "sanctions-db-01 refused login for svc_banking";

    private int _requests;

    public bool IsDown { get; set; }

    public int Requests => _requests;

    public bool IsIdempotencyKeySent { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _requests);
        IsIdempotencyKeySent = request.Headers.Contains("Idempotency-Key");
        if (IsDown)
            throw new InvalidOperationException(SecretFailure);   // not an HTTP failure: never retried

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
