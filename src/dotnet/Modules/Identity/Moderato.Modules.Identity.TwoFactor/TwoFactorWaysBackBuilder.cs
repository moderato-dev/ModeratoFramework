using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.Identity.TwoFactor;

/// <summary>What a user can do who lost the second step: the app chooses at least one, there is no default. A way that
/// is not chosen has no endpoint and is refused at the sign-in.</summary>
public sealed class TwoFactorWaysBackBuilder
{
    internal TwoFactorWaysBackBuilder()
    {
    }

    internal bool HasRecoveryCodes { get; private set; }

    internal bool HasAdministratorReset { get; private set; }

    internal bool HasMailReset { get; private set; }

    internal Action<IServiceCollection>? Phone { get; private set; }

    internal bool HasAny => HasRecoveryCodes || HasAdministratorReset || HasMailReset || Phone is not null;

    // The person hears of a reset by an administrator, and gets the code of a reset by mail.
    internal bool HasMail => HasAdministratorReset || HasMailReset;

    /// <summary>Ten codes that each work once instead of the second step, shown once when it is turned on.</summary>
    /// <returns>The same builder.</returns>
    public TwoFactorWaysBackBuilder UseRecoveryCodes()
    {
        HasRecoveryCodes = true;
        return this;
    }

    /// <summary>An administrator with <c>identity.users.reset-two-factor</c> resets it on the page of the user; needs
    /// <c>ManageUsers()</c> or <c>ManageRoles()</c>, and the mail module: the person gets a mail.</summary>
    /// <returns>The same builder.</returns>
    public TwoFactorWaysBackBuilder UseAdministratorReset()
    {
        HasAdministratorReset = true;
        return this;
    }

    /// <summary>After the password the user asks a code by mail, which resets the second step; needs the mail module.
    /// Together with <c>AddAccountMails()</c> the mailbox alone gives access: the host warns at start.</summary>
    /// <returns>The same builder.</returns>
    public TwoFactorWaysBackBuilder UseMailReset()
    {
        HasMailReset = true;
        return this;
    }

    /// <summary>As by mail, with a code to the confirmed phone number of the user, sent by the app.</summary>
    /// <typeparam name="TPhone">Sends the code; registered as scoped.</typeparam>
    /// <returns>The same builder.</returns>
    public TwoFactorWaysBackBuilder UsePhoneReset<TPhone>()
        where TPhone : class, ITwoFactorPhone
    {
        Phone = services => services.AddScoped<ITwoFactorPhone, TPhone>();
        return this;
    }
}
