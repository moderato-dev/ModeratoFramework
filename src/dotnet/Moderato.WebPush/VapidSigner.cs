using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Moderato.WebPush;

/// <summary>Makes the <c>Authorization</c> header of VAPID (RFC 8292): a JWT with ES256.</summary>
internal sealed class VapidSigner(
    VapidKeys keys,
    string subject,
    TimeProvider time
)
{
    private static readonly string Header = Base64Url.Encode("""{"typ":"JWT","alg":"ES256"}"""u8);

    public string AuthorizationFor(Uri endpoint)
    {
        var audience = endpoint.GetLeftPart(UriPartial.Authority);
        // Twelve hours: the push service refuses more than 24.
        var expires = time.GetUtcNow().AddHours(12).ToUnixTimeSeconds();
        var claims = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["aud"] = audience,
            ["exp"] = expires,
            ["sub"] = subject,
        });
        var signingInput = Header + "." + Base64Url.Encode(claims);
        using var ecdsa = keys.CreateSigner();
        var signature = ecdsa.SignData(
            Encoding.ASCII.GetBytes(signingInput),
            HashAlgorithmName.SHA256,
            DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        return $"vapid t={signingInput}.{Base64Url.Encode(signature)}, k={keys.PublicKey}";
    }
}
