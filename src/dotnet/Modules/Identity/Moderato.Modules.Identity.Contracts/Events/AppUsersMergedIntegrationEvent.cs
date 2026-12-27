using Moderato.Contracts;

namespace Moderato.Modules.Identity.Contracts.Events;

/// <summary>Two app users of one person became one: re-point references from the merged to the surviving one.</summary>
/// <param name="SurvivingAppUserId">The app user that stays.</param>
/// <param name="MergedAppUserId">The retired app user; its id is never used again.</param>
public sealed record AppUsersMergedIntegrationEvent(Guid SurvivingAppUserId, Guid MergedAppUserId)
    : IIntegrationEvent<AppUsersMergedIntegrationEvent>
{
    /// <summary>The wire name.</summary>
    public static string MessageType => "identity.app-users-merged.v1";
}
