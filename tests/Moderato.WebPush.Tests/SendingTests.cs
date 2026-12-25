using Xunit;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using B64 = System.Buffers.Text.Base64Url;

namespace Moderato.WebPush.Tests;

public sealed class SendingTests
{
    private static readonly VapidKeys Keys = VapidKeys.Generate();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task A_message_is_sent_encrypted_with_the_delivery_settings()
    {
        using var browser = Browser.Create();
        var handler = new Handler(HttpStatusCode.Created);
        var options = new WebPushSendOptions
        {
            Urgency = WebPushUrgency.High,
            Topic = "inbox",
            TimeToLive = TimeSpan.FromMinutes(5),
        };

        var result = await Client(handler).SendTextAsync(browser.Subscription(), "Hello", options, Ct);

        Assert.Equal(WebPushOutcome.Delivered, result.Outcome);
        Assert.Equal("Hello", Encoding.UTF8.GetString(browser.Decrypt(handler.Body)));
        var headers = handler.Request!.Headers;
        Assert.Equal("high", headers.GetValues("Urgency").Single());
        Assert.Equal("300", headers.GetValues("TTL").Single());
        Assert.Equal("inbox", headers.GetValues("Topic").Single());
        Assert.Contains("aes128gcm", handler.Request.Content!.Headers.ContentEncoding);
    }

    [Fact]
    public async Task The_VAPID_signature_verifies_with_the_public_key_and_names_the_push_service()
    {
        using var browser = Browser.Create();
        var handler = new Handler(HttpStatusCode.Created);
        await Client(handler).SendTextAsync(browser.Subscription(), "x", cancellationToken: Ct);

        var authorization = handler.Request!.Headers.GetValues("Authorization").Single();
        Assert.StartsWith("vapid t=", authorization, StringComparison.Ordinal);
        Assert.EndsWith($", k={Keys.PublicKey}", authorization, StringComparison.Ordinal);
        var token = authorization["vapid t=".Length..authorization.IndexOf(',', StringComparison.Ordinal)];
        var jwt = token.Split('.');
        var claims = JsonDocument.Parse(B64.DecodeFromChars(jwt[1])).RootElement;
        Assert.Equal("https://push.example.com", claims.GetProperty("aud").GetString());
        Assert.Equal("mailto:ops@example.com", claims.GetProperty("sub").GetString());
        var pub = B64.DecodeFromChars(Keys.PublicKey);
        using var verifier = ECDsa.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = pub[1..33], Y = pub[33..65] },
        });
        var signed = Encoding.ASCII.GetBytes($"{jwt[0]}.{jwt[1]}");
        var signature = B64.DecodeFromChars(jwt[2]);
        Assert.True(verifier.VerifyData(
            signed,
            signature,
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation));
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.Gone)]
    public async Task A_subscription_the_push_service_reports_as_gone_is_its_own_result(HttpStatusCode status)
    {
        using var browser = Browser.Create();

        var handler = new Handler(status);

        var result = await Client(handler).SendTextAsync(browser.Subscription(), "x", cancellationToken: Ct);

        Assert.Equal(WebPushOutcome.SubscriptionGone, result.Outcome);
        Assert.Equal((int)status, result.StatusCode);
    }

    [Fact]
    public async Task Another_failure_is_returned_with_the_status_and_the_retry_time()
    {
        using var browser = Browser.Create();
        var handler = new Handler(HttpStatusCode.TooManyRequests, "30");

        var result = await Client(handler).SendTextAsync(browser.Subscription(), "x", cancellationToken: Ct);

        Assert.Equal(WebPushOutcome.Failed, result.Outcome);
        Assert.Equal(429, result.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(30), result.RetryAfter);
    }

    [Theory]
    [InlineData("http://push.example.com/a")]
    [InlineData("https://push.example.com:8443/a")]
    [InlineData("https://user:pw@push.example.com/a")]
    [InlineData("https://localhost/a")]
    [InlineData("https://intranet/a")]
    [InlineData("https://db.internal/a")]
    [InlineData("https://127.0.0.1/a")]
    [InlineData("https://10.1.2.3/a")]
    [InlineData("https://172.16.0.1/a")]
    [InlineData("https://192.168.1.1/a")]
    [InlineData("https://169.254.169.254/latest/meta-data")]
    [InlineData("https://[::1]/a")]
    [InlineData("https://[fd00::1]/a")]
    [InlineData("https://[::ffff:10.0.0.1]/a")]
    [InlineData("https://[64:ff9b::a9fe:a9fe]/a")]
    [InlineData("https://[64:ff9b:1::a00:1]/a")]
    [InlineData("https://[2002:a00:1::]/a")]
    [InlineData("https://[::10.0.0.1]/a")]
    [InlineData("https://[2001:db8::1]/a")]
    [InlineData("not a url")]
    public async Task Only_public_https_addresses_are_called(string endpoint)
    {
        using var browser = Browser.Create();
        var handler = new Handler(HttpStatusCode.Created);
        var subscription = browser.Subscription(endpoint);

        await Assert.ThrowsAsync<ArgumentException>(
            () => Client(handler).SendTextAsync(subscription, "x", cancellationToken: Ct));

        Assert.Null(handler.Request);
    }

    [Fact]
    public void The_private_key_never_appears_in_text_or_errors()
    {
        var secret = Keys.ExportPrivateKey();
        var otherPublic = VapidKeys.Generate().PublicKey;

        var wrongPair = Assert.Throws<ArgumentException>(() => VapidKeys.FromBase64Url(otherPublic, secret));
        var notBase64 = Assert.Throws<ArgumentException>(() => VapidKeys.FromBase64Url(Keys.PublicKey, secret + "!!"));

        Assert.DoesNotContain(secret, Keys.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(secret, wrongPair.Message, StringComparison.Ordinal);
        Assert.DoesNotContain(secret, notBase64.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_generated_key_pair_can_be_read_again()
    {
        var again = VapidKeys.FromBase64Url(Keys.PublicKey, Keys.ExportPrivateKey());

        Assert.Equal(Keys.PublicKey, again.PublicKey);
    }

    private static WebPushClient Client(Handler handler)
        => new(new HttpClient(handler), Keys, "mailto:ops@example.com");

    private sealed class Handler(
        HttpStatusCode status,
        string? retryAfter = null
    ) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }

        public byte[] Body { get; private set; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Request = request;
            Body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            var response = new HttpResponseMessage(status);
            if (retryAfter is not null)
                response.Headers.TryAddWithoutValidation("Retry-After", retryAfter);

            return response;
        }
    }
}
