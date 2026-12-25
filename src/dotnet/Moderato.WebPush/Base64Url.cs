namespace Moderato.WebPush;

/// <summary>Base64url without padding, the form every web push standard uses.</summary>
internal static class Base64Url
{
    public static string Encode(ReadOnlySpan<byte> bytes) => System.Buffers.Text.Base64Url.EncodeToString(bytes);

    public static byte[] Decode(string value, string name)
    {
        try
        {
            return System.Buffers.Text.Base64Url.DecodeFromChars(value.TrimEnd('='));
        }
        catch (FormatException)
        {
            // The value is not echoed: it can be a secret.
            throw new ArgumentException($"{name} is not base64url.", name);
        }
    }
}
