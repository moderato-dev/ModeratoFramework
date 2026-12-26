using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Infrastructure;

// Before a change of how the user signs in: a session that was left open is not enough.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class OwnPasswordCheck(
    SignInManager<IdentityModuleUser> signIn
)
{
    public async Task<Result<IdentityModuleUser, PasswordCheckError>> CheckAsync(Guid userId, string password)
    {
        var users = signIn.UserManager;
        if (await users.FindByIdAsync(userId.ToString()) is not { } user)
            return (PasswordCheckError)new UserNotFoundError(userId);

        if (!await users.HasPasswordAsync(user))
            return (PasswordCheckError)new NoPasswordError();

        // Counts wrong passwords as the sign-in does: a session that was left open is no way to guess it.
        var check = await signIn.CheckPasswordSignInAsync(user, password, lockoutOnFailure: true);
        if (check.IsLockedOut)
            return (PasswordCheckError)new PasswordLockedOutError();

        if (!check.Succeeded)
            return (PasswordCheckError)new WrongPasswordError();

        return user;
    }
}
