namespace Moderato.Modules.Identity.Infrastructure;

internal enum PasswordAlgorithm
{
    Argon2id,
    Pbkdf2,
}

// Compiled into the module and into its migrations: the Migrator stores the first admin the same way.
internal sealed class PasswordHashingOptions
{
    public const string Section = "Moderato:Identity:Passwords";

    private const int MinPepperLength = 32;
    private const int MaxNameLength = 16;
    private const int MinMemoryKiB = 7 * 1024;
    private const int MaxMemoryKiB = 1024 * 1024;
    private const int MinPbkdf2Iterations = 210_000;

    public PasswordAlgorithm Algorithm { get; set; } = PasswordAlgorithm.Argon2id;

    // Not set: the only one that is configured.
    public string? CurrentPepper { get; set; }

    public string? PepperInUse =>
        string.IsNullOrEmpty(CurrentPepper) && Peppers.Count == 1 ? Peppers.Keys.Single() : CurrentPepper;

    public IDictionary<string, string> Peppers { get; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    // Lost or removed on purpose: who still has such a hash must reset the password.
    public IList<string> RetiredPeppers { get; } = [];

    public int Argon2MemoryKiB { get; set; } = 19 * 1024;

    public int Argon2Iterations { get; set; } = 2;

    public int MaxConcurrentHashes { get; set; } = Environment.ProcessorCount;

    public int Pbkdf2Iterations { get; set; } = MinPbkdf2Iterations;

    // Never the value of a pepper in a message.
    public IEnumerable<string> Failures(bool isPepperRequired)
    {
        if (string.IsNullOrEmpty(PepperInUse))
        {
            if (Peppers.Count > 0)
            {
                yield return $"Several peppers are configured: {Section}:CurrentPepper says which one new passwords "
                    + "use.";
            }
            else if (isPepperRequired)
            {
                yield return "Local passwords need a pepper, a secret of this app and environment that is not in the "
                    + $"database: set {Section}:Peppers:v1, from a secret store such as Key Vault.";
            }
        }
        else if (!Peppers.ContainsKey(PepperInUse))
        {
            yield return $"The pepper '{CurrentPepper}' of {Section}:CurrentPepper is not configured: set the secret "
                + $"{Section}:Peppers:{CurrentPepper}.";
        }

        foreach (var name in Peppers.Keys.Append(CurrentPepper).OfType<string>().Where(name => !IsName(name)))
        {
            yield return $"The pepper version '{name}' is not valid: use 1 to {MaxNameLength} letters or digits, "
                + "as v1.";
        }

        foreach (var (name, pepper) in Peppers)
        {
            if (pepper is null || pepper.Length < MinPepperLength)
                yield return $"The secret {Section}:Peppers:{name} needs at least {MinPepperLength} characters.";
            else if (pepper.StartsWith("@Microsoft.", StringComparison.OrdinalIgnoreCase))
                yield return $"The Key Vault reference of {Section}:Peppers:{name} was not resolved.";
        }

        if (Argon2MemoryKiB is < MinMemoryKiB or > MaxMemoryKiB)
            yield return $"{Section}:Argon2MemoryKiB must be {MinMemoryKiB} to {MaxMemoryKiB}.";

        if (Argon2Iterations is < 1 or > 100)
            yield return $"{Section}:Argon2Iterations must be 1 to 100.";

        if (MaxConcurrentHashes < 1)
            yield return $"{Section}:MaxConcurrentHashes must be 1 or more.";

        if (Pbkdf2Iterations < MinPbkdf2Iterations)
            yield return $"{Section}:Pbkdf2Iterations must be {MinPbkdf2Iterations} or more.";
    }

    private static bool IsName(string name) =>
        name.Length is > 0 and <= MaxNameLength && name.All(char.IsAsciiLetterOrDigit);
}
