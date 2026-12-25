using System.Security.Cryptography;
using System.Text;

namespace Moderato.WebPush;

/// <summary>Encrypts a push message for a browser: RFC 8291 on the aes128gcm coding of RFC 8188, one record.</summary>
internal static class MessageEncryption
{
    private const int RecordSize = 4096;
    private const int HeaderSize = 16 + 4 + 1 + 65;
    private const int TagSize = 16;

    /// <summary>The longest message: the push service takes bodies of 4096 bytes.</summary>
    public const int MaxPayloadBytes = RecordSize - HeaderSize - 1 - TagSize;

    public static byte[] Encrypt(byte[] payload, WebPushSubscription subscription)
    {
        // A new key pair and salt for every message (RFC 8291, section 3.1).
        using var sender = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var salt = RandomNumberGenerator.GetBytes(16);
        return Encrypt(payload, subscription, sender, salt);
    }

    public static byte[] Encrypt(byte[] payload, WebPushSubscription subscription, ECDiffieHellman sender, byte[] salt)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (payload.Length > MaxPayloadBytes)
            throw new ArgumentException($"A push message holds at most {MaxPayloadBytes} bytes.", nameof(payload));

        var browserKey = Base64Url.Decode(subscription.P256dh, nameof(subscription.P256dh));
        var authSecret = Base64Url.Decode(subscription.Auth, nameof(subscription.Auth));
        if (browserKey.Length != 65 || browserKey[0] != 4)
            throw new ArgumentException("The browser key must be 65 bytes, uncompressed P-256.", nameof(subscription));

        if (authSecret.Length != 16)
            throw new ArgumentException("The auth secret must be 16 bytes.", nameof(subscription));

        var senderPublic = PublicPoint(sender);
        using var browser = ECDiffieHellman.Create(new ECParameters
        {
            Curve = ECCurve.NamedCurves.nistP256,
            Q = new ECPoint { X = browserKey[1..33], Y = browserKey[33..65] },
        });
        var shared = sender.DeriveRawSecretAgreement(browser.PublicKey);

        var keyInfo = Concat(Encoding.ASCII.GetBytes("WebPush: info\0"), browserKey, senderPublic);
        var ikm = HKDF.DeriveKey(HashAlgorithmName.SHA256, shared, 32, authSecret, keyInfo);
        var cek = Expand(ikm, salt, 16, "Content-Encoding: aes128gcm\0");
        var nonce = Expand(ikm, salt, 12, "Content-Encoding: nonce\0");

        // The last (here only) record ends with the delimiter 0x02.
        var plain = new byte[payload.Length + 1];
        payload.CopyTo(plain, 0);
        plain[^1] = 2;

        var body = new byte[HeaderSize + plain.Length + TagSize];
        salt.CopyTo(body, 0);
        System.Buffers.Binary.BinaryPrimitives.WriteUInt32BigEndian(body.AsSpan(16, 4), RecordSize);
        body[20] = 65;
        senderPublic.CopyTo(body, 21);
        var cipher = body.AsSpan(HeaderSize, plain.Length);
        var tag = body.AsSpan(HeaderSize + plain.Length, TagSize);
#pragma warning disable CA5390 // The key is derived per message (HKDF), not hard-coded.
        using var aes = new AesGcm(cek, TagSize);
#pragma warning restore CA5390
        aes.Encrypt(nonce, plain, cipher, tag);
        return body;
    }

    private static byte[] Expand(byte[] ikm, byte[] salt, int length, string info)
        => HKDF.DeriveKey(HashAlgorithmName.SHA256, ikm, length, salt, Encoding.ASCII.GetBytes(info));

    private static byte[] PublicPoint(ECDiffieHellman key)
    {
        var p = key.ExportParameters(false);
        return Concat([4], p.Q.X!, p.Q.Y!);
    }

    private static byte[] Concat(params byte[][] parts) => [.. parts.SelectMany(p => p)];
}
