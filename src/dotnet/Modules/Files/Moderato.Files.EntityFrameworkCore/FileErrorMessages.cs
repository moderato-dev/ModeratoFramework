using Moderato.Files.Abstractions;
using Moderato.Results;

namespace Moderato.Files.EntityFrameworkCore;

// The parameters of the texts in locales/*.json.
internal static class FileErrorMessages
{
    public static IReadOnlyDictionary<string, object?>? GetParameters(DomainError error) => error switch
    {
        FileErrors.NotClean e => With(("state", StateKeyOf(e.State))),
        FileErrors.InvalidName e => With(("maximum", e.Maximum)),
        FileErrors.TooLarge e => With(("size", e.Size), ("maximum", e.Maximum)),
        FileErrors.TypeNotAllowed e => With(("extension", e.Extension), ("allowed", e.Allowed)),
        FileErrors.ContentMismatch e => With(("extension", e.Extension)),
        FileErrors.ImageTooLarge e => With(("maxPixels", e.MaxPixels / 1_000_000)),
        _ => null,
    };

    private static string StateKeyOf(FileState state) => state switch
    {
        FileState.Infected => "infected",
        FileState.ScanFailed => "scanFailed",
        FileState.Pending => "pending",
        FileState.Scanning => "scanning",
        FileState.Clean => "clean",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null),
    };

    private static Dictionary<string, object?> With(params ReadOnlySpan<(string Name, object? Value)> parameters)
    {
        var all = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var (name, value) in parameters)
            all[name] = value;

        return all;
    }
}
