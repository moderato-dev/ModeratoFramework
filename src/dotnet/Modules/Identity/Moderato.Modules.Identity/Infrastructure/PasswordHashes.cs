using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;

namespace Moderato.Modules.Identity.Infrastructure;

internal enum PasswordCheck
{
    Wrong,
    Right,
    RightButOutdated,
    RetiredPepper,
}

// The PHC string format, with the pepper version in its keyid parameter:
// $argon2id$v=19$m=19456,t=2,p=1,keyid=v1$<salt>$<hash> or $pbkdf2-sha512$i=210000,keyid=v1$<salt>$<hash>.
internal sealed class PasswordHashes(
    PasswordHashingOptions options
) : IDisposable
{
    private const string Argon2Prefix = "$argon2id$v=19$";
    private const string Pbkdf2Prefix = "$pbkdf2-sha512$";
    private const int SaltBytes = 16;
    private const int HashBytes = 32;

    // Every Argon2 hash holds its memory while it runs: the others wait.
    private readonly SemaphoreSlim _slots = new(options.MaxConcurrentHashes);

    public static bool IsOwn(string hash) => hash is ['$', ..];

    public string Hash(string password)
    {
        if (options.Failures(isPepperRequired: true).FirstOrDefault() is { } failure)
            throw new InvalidOperationException(failure);

        var settings = Current();
        var salt = RandomNumberGenerator.GetBytes(SaltBytes);
        return $"{settings}${Encode(salt)}${Encode(Compute(password, salt, settings))}";
    }

    public PasswordCheck Check(string hash, string password)
    {
        var (settings, salt, expected) = Parse(hash);
        if (!options.Peppers.ContainsKey(settings.Pepper))
        {
            if (!options.RetiredPeppers.Contains(settings.Pepper, StringComparer.OrdinalIgnoreCase))
                throw new InvalidOperationException(UnknownPepper(settings.Pepper));

            _ = Hash(password);   // costs the same time as a wrong password
            return PasswordCheck.RetiredPepper;
        }

        if (!CryptographicOperations.FixedTimeEquals(Compute(password, salt, settings), expected))
            return PasswordCheck.Wrong;

        return settings == Current() ? PasswordCheck.Right : PasswordCheck.RightButOutdated;
    }

    public static string UnknownPepper(string version) =>
        $"Stored passwords use the pepper '{version}', which is not configured: set the secret "
        + $"{PasswordHashingOptions.Section}:Peppers:{version} again. Is it lost, or may these users reset their "
        + $"password? Then add '{version}' to {PasswordHashingOptions.Section}:RetiredPeppers.";

    public void Dispose() => _slots.Dispose();

    private Settings Current()
    {
        // As the setting writes it: the log and the check at start name it the same.
        var pepper = options.PepperInUse!;
        return options.Algorithm == PasswordAlgorithm.Argon2id
            ? new Settings(PasswordAlgorithm.Argon2id, options.Argon2MemoryKiB, options.Argon2Iterations, pepper)
            : new Settings(PasswordAlgorithm.Pbkdf2, 0, options.Pbkdf2Iterations, pepper);
    }

    private byte[] Compute(string password, byte[] salt, Settings settings)
    {
        var pepper = Encoding.UTF8.GetBytes(options.Peppers[settings.Pepper]);
        var secret = Encoding.UTF8.GetBytes(password);
        if (settings.Algorithm == PasswordAlgorithm.Pbkdf2)
        {
            return Rfc2898DeriveBytes.Pbkdf2(
                HMACSHA512.HashData(pepper, secret),
                salt,
                settings.Iterations,
                HashAlgorithmName.SHA512,
                HashBytes);
        }

        _slots.Wait();
        try
        {
            var argon2 = new Argon2BytesGenerator();
            argon2.Init(new Argon2Parameters.Builder(Argon2Parameters.Argon2id)
                .WithVersion(Argon2Parameters.Version13)
                .WithMemoryAsKB(settings.MemoryKiB)
                .WithIterations(settings.Iterations)
                .WithParallelism(1)
                .WithSalt(salt)
                .WithSecret(pepper)
                .Build());
            var hash = new byte[HashBytes];
            argon2.GenerateBytes(secret, hash);
            return hash;
        }
        finally
        {
            _slots.Release();
        }
    }

    private static (Settings Settings, byte[] Salt, byte[] Hash) Parse(string hash)
    {
        var isArgon2 = hash.StartsWith(Argon2Prefix, StringComparison.Ordinal);
        var parts = hash[(isArgon2 ? Argon2Prefix : Pbkdf2Prefix).Length..].Split('$');
        if ((!isArgon2 && !hash.StartsWith(Pbkdf2Prefix, StringComparison.Ordinal)) || parts.Length != 3)
            throw new InvalidOperationException("A stored password hash has a format this version does not know.");

        var values = parts[0].Split(',')
            .Select(pair => pair.Split('=', 2))
            .ToDictionary(pair => pair[0], pair => pair[1]);
        var settings = isArgon2
            ? new Settings(PasswordAlgorithm.Argon2id, Number(values["m"]), Number(values["t"]), values["keyid"])
            : new Settings(PasswordAlgorithm.Pbkdf2, 0, Number(values["i"]), values["keyid"]);
        return (settings, Decode(parts[1]), Decode(parts[2]));
    }

    private static int Number(string text) => int.Parse(text, CultureInfo.InvariantCulture);

    private static string Encode(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=');

    private static byte[] Decode(string text) =>
        Convert.FromBase64String(text.PadRight((text.Length + 3) / 4 * 4, '='));

    [SuppressMessage("Performance", "CA1812", Justification = "Created above.")]
    private sealed record Settings(
        PasswordAlgorithm Algorithm,
        int MemoryKiB,
        int Iterations,
        string Pepper
    )
    {
        public override string ToString() => Algorithm == PasswordAlgorithm.Argon2id
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{Argon2Prefix}m={MemoryKiB},t={Iterations},p=1,keyid={Pepper}")
            : string.Create(CultureInfo.InvariantCulture, $"{Pbkdf2Prefix}i={Iterations},keyid={Pepper}");
    }
}
