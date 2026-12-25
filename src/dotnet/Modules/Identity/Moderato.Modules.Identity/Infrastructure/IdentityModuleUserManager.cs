using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Identity;

namespace Moderato.Modules.Identity.Infrastructure;

// A block that the app saves with UserManager ends the other access too, as the endpoints and the app user store do.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class IdentityModuleUserManager(
    IUserStore<IdentityModuleUser> store,
    IOptions<IdentityOptions> options,
    IPasswordHasher<IdentityModuleUser> passwordHasher,
    IEnumerable<IUserValidator<IdentityModuleUser>> userValidators,
    IEnumerable<IPasswordValidator<IdentityModuleUser>> passwordValidators,
    ILookupNormalizer keyNormalizer,
    IdentityErrorDescriber errors,
    IServiceProvider services,
    ILogger<UserManager<IdentityModuleUser>> logger
) : UserManager<IdentityModuleUser>(
    store,
    options,
    passwordHasher,
    userValidators,
    passwordValidators,
    keyNormalizer,
    errors,
    services,
    logger)
{
    private readonly IServiceProvider _services = services;

    // Every save of a blocked user, not only the one that blocks: saving again retries what failed.
    protected override async Task<IdentityResult> UpdateUserAsync(IdentityModuleUser user)
    {
        var result = await base.UpdateUserAsync(user);
        if (result.Succeeded && !user.IsEnabled)
            await _services.EndAccessAsync(AppUserId.From(user.Id), CancellationToken);

        return result;
    }
}
