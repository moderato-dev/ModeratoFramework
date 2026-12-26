namespace Moderato.Modules.Identity.Application;

// What the app chose: users only (ManageUsers), or their roles too (ManageRoles).
internal sealed record UserAdministration(bool CanManageRoles)
{
    public bool CanInvite { get; init; }

    public bool CanResetTwoFactor { get; init; }

    public bool CanRemoveLogins { get; init; }

    public bool CanMerge { get; init; }
}
