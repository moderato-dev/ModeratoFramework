using Moderato.Auditing.Abstractions;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class ChangeOwnPassword(
    IOwnPassword password,
    ReadOwnAccount reader,
    IAuditScopeFactory audits
) : ICommandHandler<ChangeOwnPasswordRequest, Result<ChangeOwnPasswordError>>
{
    public async Task<Result<ChangeOwnPasswordError>> HandleAsync(
        ChangeOwnPasswordRequest command,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.own-password-changed");

        return await password.ChangeAsync(
            reader.UserId,
            command.CurrentPassword,
            command.NewPassword,
            cancellationToken);
    }
}
