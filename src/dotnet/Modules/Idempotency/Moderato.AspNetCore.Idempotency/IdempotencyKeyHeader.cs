using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Moderato.AspNetCore.Idempotency;

// draft-ietf-httpapi-idempotency-key-header-09: the value is an RFC 9651 String ("8e03978e"), \" and \\ escaped.
internal static class IdempotencyKeyHeader
{
    private const int MaxLength = 255;

    public static bool TryParse(string? value, [NotNullWhen(true)] out string? key)
    {
        key = null;
        var text = value.AsSpan().Trim(' ');
        if (text.Length < 2 || text[0] != '"' || text[^1] != '"')
            return false;

        var content = new StringBuilder(text.Length);
        for (var index = 1; index < text.Length - 1; index++)
        {
            var character = text[index];
            if (character == '\\')
            {
                index++;
                character = text[index];
                if (index == text.Length - 1 || character is not ('"' or '\\'))
                    return false;
            }
            else if (character is '"' or < ' ' or > '~')
            {
                return false;
            }

            content.Append(character);
        }

        if (content.Length > MaxLength || string.IsNullOrWhiteSpace(content.ToString()))
            return false;

        key = content.ToString();
        return true;
    }
}
