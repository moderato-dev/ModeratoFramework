namespace Moderato.Modules.AuthorizationServer;

// The permission groups a personal key may have (AllowPersonalKeys).
internal sealed class PersonalKeyGroups(
    IReadOnlyCollection<string> names
)
{
    public IReadOnlyCollection<string> Names { get; } = names;
}
