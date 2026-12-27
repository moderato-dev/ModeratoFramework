using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ChangeOwnPassword(
    IOwnPassword password,
    ReadOwnAccount reader
) : ICommandHandler<ChangeOwnPasswordRequest, Result<ChangeOwnPasswordError>>
{
    public Task<Result<ChangeOwnPasswordError>> HandleAsync(
        ChangeOwnPasswordRequest command,
        CancellationToken cancellationToken) =>
        password.ChangeAsync(reader.UserId, command.CurrentPassword, command.NewPassword, cancellationToken);
}
