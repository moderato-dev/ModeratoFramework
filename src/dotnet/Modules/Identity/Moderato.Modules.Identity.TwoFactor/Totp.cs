using System.Buffers.Binary;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Moderato.Modules.Identity.TwoFactor;

// RFC 6238 as every authenticator app has it: HMAC-SHA1, 30 seconds, 6 digits.
internal static class Totp
{
    private const int StepSeconds = 30;
    private const int KeyLength = 20;
    private const int CodeModulus = 1_000_000;
    private const string Base32 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";

    public static byte[] CreateKey() => RandomNumberGenerator.GetBytes(KeyLength);

    // The time step of the code; null: wrong. The clock of the phone may be one step off, and no step up to `after`
    // counts: a code works once.
    public static long? FindStep(byte[] key, string code, DateTimeOffset now, long after = 0)
    {
        var current = StepOf(now);
        long? found = null;
        for (var step = current - 1; step <= current + 1; step++)
        {
            var isRight = CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(CodeOf(key, step)),
                Encoding.UTF8.GetBytes(code));
            if (isRight && step > after)
                found ??= step;
        }

        return found;
    }

    public static long StepOf(DateTimeOffset time) => time.ToUnixTimeSeconds() / StepSeconds;

    [SuppressMessage("Security", "CA5350", Justification = "Authenticator apps support no other hash (RFC 6238).")]
    public static string CodeOf(byte[] key, long step)
    {
        Span<byte> counter = stackalloc byte[sizeof(long)];
        BinaryPrimitives.WriteInt64BigEndian(counter, step);
        Span<byte> hash = stackalloc byte[HMACSHA1.HashSizeInBytes];
        HMACSHA1.HashData(key, counter, hash);
        var offset = hash[^1] & 0x0F;
        var number = BinaryPrimitives.ReadInt32BigEndian(hash[offset..]) & int.MaxValue;
        return (number % CodeModulus).ToString("D6", CultureInfo.InvariantCulture);
    }

    public static string ToBase32(byte[] key)
    {
        var text = new StringBuilder();
        var (buffer, bits) = (0, 0);
        foreach (var part in key)
        {
            buffer = (buffer << 8 | part) & 0xFFFF;
            for (bits += 8; bits >= 5; bits -= 5)
                text.Append(Base32[buffer >> (bits - 5) & 31]);
        }

        return text.ToString();
    }
}
