using Moderato.Contracts;
using Moderato.Domain;

namespace Moderato.Modules.Identity.Domain;

// An own role, or what an administrator set on a static role (its name and permissions stay in code).
internal sealed class Role : AggregateRoot
{
    private const char Separator = '\n';

    private Role()
    {
    }

    public Guid Id { get; private set; }

    // What a user's role row holds: the name of a static role, the id of an own role. Never changes.
    public string Key { get; private set; } = "";

    // Null: a static role.
    public string? Name { get; private set; }

    public string? Description { get; private set; }

    public string PermissionList { get; private set; } = "";

    public bool IsDisabled { get; private set; }

    public bool IsDefault { get; private set; }

    public IReadOnlyList<string> Permissions =>
        PermissionList.Split(Separator, StringSplitOptions.RemoveEmptyEntries);

    public static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim().Length <= StringLengths.Name;

    public static Role OfStatic(string name, TimeProvider time) =>
        new() { Id = Guid.CreateVersion7(time.GetUtcNow()), Key = name };

    public static Role Own(string name, string? description, IEnumerable<string> permissions, TimeProvider time)
    {
        var id = Guid.CreateVersion7(time.GetUtcNow());
        var role = new Role { Id = id, Key = id.ToString() };
        role.Edit(name, description, permissions);
        return role;
    }

    public void Edit(string name, string? description, IEnumerable<string> permissions)
    {
        Name = name.Trim();
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        PermissionList = string.Join(
            Separator,
            permissions.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
    }

    public void Disable() => IsDisabled = true;

    public void Enable() => IsDisabled = false;

    public void MakeDefault() => IsDefault = true;

    public void MakeNotDefault() => IsDefault = false;
}
