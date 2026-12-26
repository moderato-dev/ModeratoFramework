using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Moderato.Modules.Identity.AccountMail;

// 256 random bits: only the hash is stored, and it needs no salt.
internal static class InvitationToken
{
    public static string Create() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));

    public static string HashOf(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
