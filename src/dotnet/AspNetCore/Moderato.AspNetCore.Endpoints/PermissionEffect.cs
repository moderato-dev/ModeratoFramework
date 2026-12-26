namespace Moderato.AspNetCore.Endpoints;

/// <summary>What the use cases behind a permission do at most. Told to AI clients, which ask their user before a change
/// or a deletion; it gives and refuses nothing.</summary>
public enum PermissionEffect
{
    /// <summary>They only read.</summary>
    Reads,

    /// <summary>They add or change; nothing gets lost.</summary>
    Changes,

    /// <summary>They delete, overwrite or decide something that cannot be undone.</summary>
    Destroys,
}
