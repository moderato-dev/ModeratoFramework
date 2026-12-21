using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Payments.Infrastructure.FakePsp;

/// <summary>
/// The PSP's webhook signature: header <see cref="Header"/> = <c>t=&lt;unix seconds&gt;,v1=&lt;hex&gt;</c>, where v1 is
/// HMAC-SHA256(secret, <c>"&lt;t&gt;.&lt;raw body&gt;"</c>). Checked in constant time, with a timestamp tolerance
/// against replays.
/// </summary>
public static class FakePspWebhookSignature
{
    /// <summary>The signature header.</summary>
    public const string Header = "FakePsp-Signature";

    /// <summary>
    /// The header value for <paramref name="body"/> signed at <paramref name="timestamp"/> (the PSP's side; tests).
    /// </summary>
    /// <param name="secret">The shared secret.</param>
    /// <param name="body">The raw body.</param>
    /// <param name="timestamp">When it is signed.</param>
    /// <returns>The header value.</returns>
    public static string Create(string secret, string body, DateTimeOffset timestamp)
    {
        var t = timestamp.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        return $"t={t},v1={Convert.ToHexStringLower(Compute(secret, t, body))}";
    }

    /// <summary>
    /// Whether <paramref name="header"/> is a valid signature of <paramref name="body"/>, made within
    /// <paramref name="tolerance"/> of <paramref name="now"/>.
    /// </summary>
    /// <param name="secret">The shared secret.</param>
    /// <param name="body">The raw body.</param>
    /// <param name="header">The header value, if any.</param>
    /// <param name="now">Now.</param>
    /// <param name="tolerance">The allowed age (both ways).</param>
    /// <returns><see langword="true"/> when authentic and fresh.</returns>
    public static bool IsValid(string secret, string body, string? header, DateTimeOffset now, TimeSpan tolerance)
    {
        ArgumentException.ThrowIfNullOrEmpty(secret);
        ArgumentNullException.ThrowIfNull(body);
        if (string.IsNullOrEmpty(header))
            return false;

        string? t = null;
        string? v1 = null;
        foreach (var part in header.Split(',', StringSplitOptions.TrimEntries))
        {
            if (part.StartsWith("t=", StringComparison.Ordinal))
                t = part[2..];
            else if (part.StartsWith("v1=", StringComparison.Ordinal))
                v1 = part[3..];
        }

        if (t is null || v1 is null || !long.TryParse(
            t,
            NumberStyles.None,
            CultureInfo.InvariantCulture,
            out var seconds))
            return false;

        if (seconds < DateTimeOffset.MinValue.ToUnixTimeSeconds()
            || seconds > DateTimeOffset.MaxValue.ToUnixTimeSeconds())
            return false;

        if ((now - DateTimeOffset.FromUnixTimeSeconds(seconds)).Duration() > tolerance)
            return false;

        byte[] given;
        try
        {
            given = Convert.FromHexString(v1);
        }
        catch (FormatException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(given, Compute(secret, t, body));
    }

    private static byte[] Compute(string secret, string t, string body) =>
        HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes($"{t}.{body}"));
}
