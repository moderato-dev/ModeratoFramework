using System.IO.Compression;

namespace Moderato.Modules.Identity.Infrastructure;

internal static class CommonPasswords
{
    private const string Resource = "common-passwords.txt.gz";

    private static readonly Lazy<HashSet<string>> All = new(Read);

    public static bool Contains(string password) => All.Value.Contains(password);

    private static HashSet<string> Read()
    {
        using var resource = typeof(CommonPasswords).Assembly.GetManifestResourceStream(Resource)!;
        using var reader = new StreamReader(new GZipStream(resource, CompressionMode.Decompress));
        var passwords = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        while (reader.ReadLine() is { } password)
            passwords.Add(password);

        return passwords;
    }
}
