using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ChangeOwnPassword(
    IOwnPassword password,
    ReadOwnAccount reader
)
{
    public Task<Result<ChangeOwnPasswordError>> HandleAsync(
        ChangeOwnPasswordRequest request,
        CancellationToken cancellationToken) =>
        password.ChangeAsync(reader.UserId, request.CurrentPassword, request.NewPassword, cancellationToken);
}
