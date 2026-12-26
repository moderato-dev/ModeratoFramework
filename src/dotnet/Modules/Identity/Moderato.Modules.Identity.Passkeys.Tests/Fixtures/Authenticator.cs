using System.Buffers.Binary;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Moderato.Modules.Identity.Tests;

// A device with one passkey (ES256, no attestation), as a browser answers for it.
internal sealed class Authenticator : IDisposable
{
    private const byte UserPresent = 0x01;
    private const byte UserVerified = 0x04;
    private const byte HasCredential = 0x40;

    private readonly ECDsa _key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly byte[] _id = RandomNumberGenerator.GetBytes(32);
    private string _userHandle = "";
    private uint _count;

    public string Id => Base64Url.EncodeToString(_id);

    public string Create(string options, bool isUserVerified = true)
    {
        var asked = JsonElement.Parse(options);
        _userHandle = asked.GetProperty("user").GetProperty("id").GetString()!;
        var client = ClientData("webauthn.create", asked);
        var data = AuthenticatorData(
            asked.GetProperty("rp").GetProperty("id").GetString()!,
            isUserVerified,
            CredentialData());
        byte[] attestation =
        [
            0xA3, .. Text("fmt"), .. Text("none"), .. Text("attStmt"), 0xA0, .. Text("authData"),
            0x59, (byte)(data.Length >> 8), (byte)data.Length, .. data,
        ];
        return Credential(new
        {
            clientDataJSON = Base64Url.EncodeToString(client),
            attestationObject = Base64Url.EncodeToString(attestation),
            transports = Array.Empty<string>(),
        });
    }

    public string Get(string options, bool isUserVerified = true)
    {
        var asked = JsonElement.Parse(options);
        var client = ClientData("webauthn.get", asked);
        var data = AuthenticatorData(asked.GetProperty("rpId").GetString()!, isUserVerified, []);
        var signature = _key.SignData(
            [.. data, .. SHA256.HashData(client)],
            HashAlgorithmName.SHA256,
            DSASignatureFormat.Rfc3279DerSequence);
        return Credential(new
        {
            clientDataJSON = Base64Url.EncodeToString(client),
            authenticatorData = Base64Url.EncodeToString(data),
            signature = Base64Url.EncodeToString(signature),
            userHandle = _userHandle,
        });
    }

    public void Dispose() => _key.Dispose();

    private string Credential(object response) => JsonSerializer.Serialize(new
    {
        id = Id,
        rawId = Id,
        type = "public-key",
        clientExtensionResults = new { },
        response,
    });

    private static byte[] ClientData(string type, JsonElement asked) => JsonSerializer.SerializeToUtf8Bytes(new
    {
        type,
        challenge = asked.GetProperty("challenge").GetString(),
        origin = "https://app.test",
        crossOrigin = false,
    });

    private byte[] AuthenticatorData(string domain, bool isUserVerified, byte[] credential)
    {
        var flags = UserPresent | (isUserVerified ? UserVerified : 0) | (credential.Length > 0 ? HasCredential : 0);
        var count = new byte[sizeof(uint)];
        BinaryPrimitives.WriteUInt32BigEndian(count, ++_count);
        return [.. SHA256.HashData(Encoding.UTF8.GetBytes(domain)), (byte)flags, .. count, .. credential];
    }

    // The public key in COSE: kty 2, alg -7, crv 1, x, y.
    private byte[] CredentialData()
    {
        var point = _key.ExportParameters(includePrivateParameters: false).Q;
        return
        [
            .. new byte[16], 0, (byte)_id.Length, .. _id,
            0xA5, 0x01, 0x02, 0x03, 0x26, 0x20, 0x01,
            0x21, 0x58, 0x20, .. point.X!,
            0x22, 0x58, 0x20, .. point.Y!,
        ];
    }

    private static byte[] Text(string text) => [(byte)(0x60 | text.Length), .. Encoding.ASCII.GetBytes(text)];
}
