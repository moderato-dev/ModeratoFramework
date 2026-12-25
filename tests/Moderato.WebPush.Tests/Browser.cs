using System.Security.Cryptography;
using System.Text;
using B64 = System.Buffers.Text.Base64Url;

namespace Moderato.WebPush.Tests;

/// <summary>A browser: owns the keys of a subscription and decrypts what was sent (RFC 8291, section 3.4),
/// by its own code path.</summary>
internal sealed class Browser : IDisposable
{
    private readonly ECDiffieHellman _key;
    private readonly byte[] _auth;

    private Browser(ECDiffieHellman key, byte[] auth)
    {
        _key = key;
        _auth = auth;
        var p = key.ExportParameters(false);
        Public = [4, .. p.Q.X!, .. p.Q.Y!];
    }

    public byte[] Public { get; }

    public static Browser Create()
        => new(ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256), RandomNumberGenerator.GetBytes(16));

    public void Dispose() => _key.Dispose();

    public WebPushSubscription Subscription(string endpoint = "https://push.example.com/send/abc")
        => new(endpoint, B64.EncodeToString(Public), B64.EncodeToString(_auth));

    public byte[] Decrypt(byte[] body)
    {
        var salt = body[..16];
        var idLength = body[20];
        var senderPublic = body[21..(21 + idLength)];
        var cipher = body[(21 + idLength)..];
        using var sender = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = senderPublic[1..33], Y = senderPublic[33..65] },
        });
        var shared = _key.DeriveRawSecretAgreement(sender.PublicKey);
        var info = Encoding.ASCII.GetBytes("WebPush: info\0").Concat(Public).Concat(senderPublic).ToArray();
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, _auth, info);
        var cek = Expand(ikm, salt, 16, "Content-Encoding: aes128gcm\0");
        var nonce = Expand(ikm, salt, 12, "Content-Encoding: nonce\0");
        var plain = new byte[cipher.Length - 16];
#pragma warning disable CA5390 // The key is derived per message.
        using var aes = new AesGcm(cek, 16);
#pragma warning restore CA5390
        aes.Decrypt(nonce, cipher.AsSpan(0, plain.Length), cipher.AsSpan(plain.Length), plain);
        var end = Array.FindLastIndex(plain, b => b != 0);
        if (plain[end] != 2)
            throw new CryptographicException("Missing delimiter.");

        return plain[..end];
    }

    private static byte[] Expand(byte[] ikm, byte[] salt, int length, string info)
        => HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, length, salt, Encoding.ASCII.GetBytes(info));
}
