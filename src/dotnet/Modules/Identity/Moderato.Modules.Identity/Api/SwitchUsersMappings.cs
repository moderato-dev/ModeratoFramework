using Moderato.Localization;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Results;

namespace Moderato.Modules.Identity.Api;

internal static class SwitchUsersMappings
{
    public static SwitchUsersResponse ToResponse(
        this IReadOnlyList<(Guid UserId, SwitchUserError Error)> refused,
        DomainErrorLocalizer texts) => new()
        {
            Refused = [.. refused.Select(user => ToItem(user.UserId, texts.Localize(DomainError.From(user.Error))))],
        };

    private static RefusedUser ToItem(Guid userId, LocalizedDomainError error) => new()
    {
        AppUserId = userId,
        Code = error.Code,
        Detail = error.Detail,
    };
}
