using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.Modules.Identity.Infrastructure;

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class IdentityModuleSignInManager(
    UserManager<IdentityModuleUser> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<IdentityModuleUser> claimsFactory,
    IOptions<IdentityOptions> options,
    ILogger<SignInManager<IdentityModuleUser>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<IdentityModuleUser> confirmation
) : SignInManager<IdentityModuleUser>(
    userManager,
    contextAccessor,
    claimsFactory,
    options,
    logger,
    schemes,
    confirmation)
{
    public override async Task<bool> CanSignInAsync(IdentityModuleUser user) =>
        user.IsEnabled && await base.CanSignInAsync(user);

    // Identity asks its own code providers, which this module does not use: a right password would then forget the
    // wrong codes, and the lockout would not limit guessing them.
    public override Task<bool> IsTwoFactorEnabledAsync(IdentityModuleUser user) =>
        Task.FromResult(user.TwoFactorEnabled);
}
