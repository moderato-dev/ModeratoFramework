namespace Moderato.AspNetCore.Identity;

/// <summary>A role the app declares in a class of its own, added with <c>AddRole&lt;TRole&gt;()</c>.</summary>
public interface IStaticRole
{
    /// <summary>The role, e.g. <c>admin</c>. Stored with its users, so it never changes.</summary>
    static abstract string Name { get; }

    /// <summary>On which levels it can be given to a user.</summary>
    static abstract RoleLevels Levels { get; }

    /// <summary>Its permissions, e.g. <c>BankingPermissions.AccountsOpen</c>.</summary>
    static abstract IEnumerable<string> Permissions { get; }
}
