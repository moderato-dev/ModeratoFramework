using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal interface IOwnPassword
{
    OwnPasswordRules Rules { get; }

    // Ends every session of the user, also this one.
    Task<Result<ChangeOwnPasswordError>> ChangeAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken);
}
