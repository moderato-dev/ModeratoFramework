using System.Security.Cryptography;
using System.Text;

namespace Moderato.Modules.Identity.TwoFactor;

// 79 random bits each: a fast hash is enough. The user is in the hash, so equal codes of two users differ.
internal static class RecoveryCodes
{
    private const int Count = 10;
    private const int Length = 16;
    private const int GroupLength = 4;

    // Without characters that look alike: people write them down.
    private const string Characters = "abcdefghjkmnpqrstuvwxyz23456789";

    public static IReadOnlyList<string> Create() =>
    [
        .. Enumerable.Range(0, Count).Select(_ => string.Join(
            '-',
            RandomNumberGenerator.GetItems<char>(Characters, Length)
                .Chunk(GroupLength)
                .Select(group => new string(group)))),
    ];

    public static string Join(Guid userId, IEnumerable<string> codes) =>
        string.Join(' ', codes.Select(code => HashOf(userId, code)));

    public static int CountOf(string hashes) => Split(hashes).Length;

    // The hashes without the one of this code; null: there is no such code.
    public static string? Without(string hashes, Guid userId, string code)
    {
        var known = Split(hashes);
        var hash = HashOf(userId, code);
        return known.Contains(hash, StringComparer.Ordinal)
            ? string.Join(' ', known.Where(other => other != hash))
            : null;
    }

    private static string[] Split(string hashes) => hashes.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    // As people type it: capitals, spaces and dashes do not matter.
    private static string HashOf(Guid userId, string code)
    {
        var letters = new string([.. code.Where(char.IsAsciiLetterOrDigit).Select(char.ToLowerInvariant)]);
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{userId:N}:{letters}")));
    }
}
