using System.Security.Cryptography;

namespace Moderato.Testing.Integration;

// One for the whole run: two hosts on one test database read each other's passwords.
internal static class TestRunSecret
{
    public static string Value { get; } = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));
}
