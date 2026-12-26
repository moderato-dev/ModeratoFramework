namespace Moderato.Units.Abstractions;

/// <summary>Where the current user has a permission (ADR-0061): for a list over units and for a check on one unit.
/// Default: a permission of the signed-in user counts for every unit. The identity module with <c>ManageRoles</c> also
/// knows the roles per unit.</summary>
public interface IUnitAccess
{
    /// <summary>The units on which the current user has the permission.</summary>
    /// <param name="permission">The permission, e.g. <c>BankingPermissions.BoxesRead</c>.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ValueTask<VisibleUnits> GetAsync(string permission, CancellationToken cancellationToken);
}
