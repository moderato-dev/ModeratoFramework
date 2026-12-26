using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Modules.Identity.Application;
using Moderato.AspNetCore.Identity;

namespace Moderato.Modules.Identity.Infrastructure;

// A block or another password that the app saves with UserManager ends the other access too, as the endpoints and the
// app user store do.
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
    private IdentityModuleUser? _checked;
    private string? _checkedStamp;

    // Identity stores an outdated hash again while it checks the password, with a new security stamp. It is the same
    // password: the sessions of the user go on.
    public override async Task<bool> CheckPasswordAsync(IdentityModuleUser user, string password)
    {
        (_checked, _checkedStamp) = (user, user?.SecurityStamp);
        try
        {
            return await base.CheckPasswordAsync(user!, password);
        }
        finally
        {
            _checked = null;
        }
    }

    public override async Task<IdentityResult> AddPasswordAsync(IdentityModuleUser user, string password) =>
        await AfterPasswordChangeAsync(user, await base.AddPasswordAsync(user, password));

    public override async Task<IdentityResult> ChangePasswordAsync(
        IdentityModuleUser user,
        string currentPassword,
        string newPassword) =>
        await AfterPasswordChangeAsync(user, await base.ChangePasswordAsync(user, currentPassword, newPassword));

    public override async Task<IdentityResult> ResetPasswordAsync(
        IdentityModuleUser user,
        string token,
        string newPassword) =>
        await AfterPasswordChangeAsync(user, await base.ResetPasswordAsync(user, token, newPassword));

    public override async Task<IdentityResult> RemovePasswordAsync(IdentityModuleUser user) =>
        await AfterPasswordChangeAsync(user, await base.RemovePasswordAsync(user));

    private async Task<IdentityResult> AfterPasswordChangeAsync(IdentityModuleUser user, IdentityResult result)
    {
        if (result.Succeeded)
            await _services.EndAccessAfterPasswordChangeAsync(AppUserId.From(user.Id), CancellationToken);

        return result;
    }

    // Every save of a blocked user, not only the one that blocks: saving again retries what failed.
    protected override async Task<IdentityResult> UpdateUserAsync(IdentityModuleUser user)
    {
        if (_checked == user && _checkedStamp is not null)
            user.SecurityStamp = _checkedStamp;

        var result = await base.UpdateUserAsync(user);
        if (result.Succeeded && !user.IsEnabled)
            await _services.EndAccessAsync(AppUserId.From(user.Id), CancellationToken);

        return result;
    }
}
