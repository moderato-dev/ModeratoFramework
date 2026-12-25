using System.Security.Cryptography;

namespace Moderato.WebPush;

/// <summary>The key pair of an app (VAPID, RFC 8292): signs requests so push services know the sender.</summary>
public sealed class VapidKeys
{
    private readonly byte[] _private;

    private VapidKeys(byte[] publicKey, byte[] privateKey)
    {
        PublicKey = Base64Url.Encode(publicKey);
        _private = privateKey;
        PublicKeyBytes = publicKey;
    }

    /// <summary>The public key, base64url.</summary>
    public string PublicKey { get; }

    internal byte[] PublicKeyBytes { get; }

    /// <summary>Makes a new key pair; do it once per app and keep the private key in the secret store.</summary>
    /// <returns>The keys.</returns>
    public static VapidKeys Generate()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return FromParameters(key.ExportParameters(true));
    }

    /// <summary>Reads a key pair.</summary>
    /// <param name="publicKey">Base64url, 65 bytes.</param>
    /// <param name="privateKey">Base64url, 32 bytes.</param>
    /// <returns>The keys.</returns>
    /// <exception cref="ArgumentException">A key is not a P-256 key. The message never contains a key.</exception>
    public static VapidKeys FromBase64Url(string publicKey, string privateKey)
    {
        ArgumentException.ThrowIfNullOrEmpty(publicKey);
        ArgumentException.ThrowIfNullOrEmpty(privateKey);
        var pub = Base64Url.Decode(publicKey, nameof(publicKey));
        var priv = Base64Url.Decode(privateKey, nameof(privateKey));
        if (pub.Length != 65 || pub[0] != 4)
            throw new ArgumentException("The public key must be 65 bytes, uncompressed P-256.", nameof(publicKey));

        if (priv.Length != 32)
            throw new ArgumentException("The private key must be 32 bytes.", nameof(privateKey));

        var keys = new VapidKeys(pub, priv);
        // Fails now, not at the first send, when the two keys do not belong together.
        try
        {
            using var ecdsa = keys.CreateSigner();
            var check = ecdsa.ExportParameters(false);
            var matches = check.Q.X!.AsSpan().SequenceEqual(pub.AsSpan(1, 32))
                && check.Q.Y!.AsSpan().SequenceEqual(pub.AsSpan(33, 32));
            if (!matches)
                throw new ArgumentException("The public key does not belong to the private key.", nameof(publicKey));
        }
        catch (CryptographicException)
        {
            throw new ArgumentException("The private key is not a valid P-256 key.", nameof(privateKey));
        }

        return keys;
    }

    /// <summary>The private key is not shown.</summary>
    /// <returns>The public key only.</returns>
    public override string ToString() => $"VapidKeys {{ PublicKey = {PublicKey} }}";

    /// <summary>The private key as base64url, for storing it once after <see cref="Generate"/>.</summary>
    /// <returns>The private key.</returns>
    public string ExportPrivateKey() => Base64Url.Encode(_private);

    internal ECDsa CreateSigner() => ECDsa.Create(new ECParameters
    {
        Curve = ECCurve.NamedCurves.nistP256,
        D = _private,
        Q = new ECPoint { X = PublicKeyBytes[1..33], Y = PublicKeyBytes[33..65] },
    });

    private static VapidKeys FromParameters(ECParameters p)
    {
        var pub = new byte[65];
        pub[0] = 4;
        p.Q.X!.CopyTo(pub, 1);
        p.Q.Y!.CopyTo(pub, 33);
        return new VapidKeys(pub, p.D!);
    }
}
