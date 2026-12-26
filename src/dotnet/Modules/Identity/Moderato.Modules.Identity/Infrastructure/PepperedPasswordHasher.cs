using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.Modules.Identity.Infrastructure;

// Checks the hashes of ASP.NET Core Identity's own hasher too: Identity then stores the password the new way.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed partial class PepperedPasswordHasher(
    IOptions<PasswordHashingOptions> options,
    ILogger<PepperedPasswordHasher> logger
) : IPasswordHasher<IdentityModuleUser>,
    IDisposable
{
    private readonly PasswordHashes _hashes = new(options.Value);
    private readonly PasswordHasher<IdentityModuleUser> _identity = new();

    public string HashPassword(IdentityModuleUser user, string password) => _hashes.Hash(password);

    public PasswordVerificationResult VerifyHashedPassword(
        IdentityModuleUser user,
        string hashedPassword,
        string providedPassword)
    {
        if (!PasswordHashes.IsOwn(hashedPassword))
        {
            return _identity.VerifyHashedPassword(user, hashedPassword, providedPassword)
                == PasswordVerificationResult.Failed
                    ? PasswordVerificationResult.Failed
                    : PasswordVerificationResult.SuccessRehashNeeded;
        }

        switch (_hashes.Check(hashedPassword, providedPassword))
        {
            case PasswordCheck.Right:
                return PasswordVerificationResult.Success;
            case PasswordCheck.RightButOutdated:
                return PasswordVerificationResult.SuccessRehashNeeded;
            case PasswordCheck.RetiredPepper:
                LogRetired(logger, user.Id);
                return PasswordVerificationResult.Failed;
            default:
                return PasswordVerificationResult.Failed;
        }
    }

    public void Dispose() => _hashes.Dispose();

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "The password of user {UserId} uses a retired pepper and cannot be checked: the user must reset it")]
    private static partial void LogRetired(ILogger logger, Guid userId);
}
