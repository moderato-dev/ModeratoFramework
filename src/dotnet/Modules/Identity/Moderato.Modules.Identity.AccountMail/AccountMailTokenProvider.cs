using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.AccountMail;

/// <summary>The lifetime of the links in the mails of this package.</summary>
internal sealed class AccountMailTokenOptions : DataProtectionTokenProviderOptions
{
    public AccountMailTokenOptions()
    {
        Name = AccountMailTokenProvider.ProviderName;
        TokenLifespan = TimeSpan.FromHours(1);
    }
}

// Reset and email-change tokens expire with the mail (1 hour); the other tokens keep the default.
internal sealed class AccountMailTokenProvider(
    IDataProtectionProvider protection,
    IOptions<AccountMailTokenOptions> options,
    ILogger<DataProtectorTokenProvider<IdentityModuleUser>> logger
) : DataProtectorTokenProvider<IdentityModuleUser>(protection, options, logger)
{
    public const string ProviderName = "ModeratoAccountMail";
}
