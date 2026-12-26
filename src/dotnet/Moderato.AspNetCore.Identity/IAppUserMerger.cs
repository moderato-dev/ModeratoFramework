namespace Moderato.AspNetCore.Identity;

/// <summary>Makes one app user of two, in the tenant of the scope. Only in an app that allows it:
/// <c>AddLoginLinks(links => links.AllowMerging())</c> of the identity module.</summary>
public interface IAppUserMerger
{
    /// <summary>One transaction, with one <c>AppUsersMerged</c> event.</summary>
    /// <param name="surviving">The user that stays; it gets the logins and roles.</param>
    /// <param name="merged">The user that is retired: its sessions and connected applications end.</param>
    /// <param name="ct">The cancellation token.</param>
    /// <returns><see langword="false"/>: refused, nothing changed.</returns>
    Task<bool> MergeAsync(AppUserId surviving, AppUserId merged, CancellationToken ct);
}
