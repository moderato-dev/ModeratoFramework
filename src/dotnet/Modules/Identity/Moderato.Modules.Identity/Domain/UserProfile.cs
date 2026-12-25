using System.Text.Json;
using Moderato.Domain;

namespace Moderato.Modules.Identity.Domain;

// What the user chose, next to the user of ASP.NET Core Identity. There is none before the first change (version 0).
internal sealed class UserProfile : AggregateRoot
{
    private UserProfile()
    {
    }

    public Guid UserId { get; private set; }

    public string? Language { get; private set; }

    public string? TimeZone { get; private set; }

    public Guid? AvatarFileId { get; private set; }

    // JSON: the app's fields differ per app.
    public string FieldValues { get; private set; } = "{}";

    public IReadOnlyDictionary<string, string> Fields =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(FieldValues) ?? [];

    public static UserProfile Of(Guid userId) => new() { UserId = userId };

    // The value of a field that the app does not know (any more) stays.
    public void Edit(string? language, string? timeZone, IReadOnlyDictionary<string, string?> fields)
    {
        Language = language;
        TimeZone = timeZone;
        var values = new SortedDictionary<string, string>(Fields.ToDictionary(), StringComparer.Ordinal);
        foreach (var (key, value) in fields)
        {
            if (value is null)
                values.Remove(key);
            else
                values[key] = value;
        }

        FieldValues = JsonSerializer.Serialize(values);
    }

    public void SetAvatar(Guid fileId) => AvatarFileId = fileId;

    public void RemoveAvatar() => AvatarFileId = null;
}
