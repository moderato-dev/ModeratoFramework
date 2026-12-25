using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Mail.Abstractions;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.MailTemplates.Application;

// The profile of the identity module when the app has it, else what the identity provider said at sign-in.
internal sealed class OwnMailAddress(
    ICurrentUser user,
    IServiceProvider services
)
{
    public async Task<MailRecipient?> FindAsync(CancellationToken cancellationToken)
    {
        if (user.UserId is not { } userId)
            return null;

        if (services.GetService<IUserProfiles>() is { } profiles
            && Guid.TryParse(userId, out var id)
            && await profiles.FindAsync(id, cancellationToken) is { Email: { Length: > 0 } email } profile)
            return MailRecipient.User(userId, email, profile.Name) with { TimeZone = profile.TimeZone };

        return user.Principal.FindFirst("email")?.Value is { Length: > 0 } claimed
            ? MailRecipient.User(userId, claimed, user.Principal.FindFirst("name")?.Value)
            : null;
    }
}
