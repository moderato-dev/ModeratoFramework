using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging;

namespace Moderato.Modules.Identity.Infrastructure;

/// <summary>An opt-in feature of the identity module that lives in its own package (ID-D10), such as the account
/// mails. Added with <see cref="IdentityModuleBuilder.AddFeature"/>; a package that is not referenced is not in
/// the app.</summary>
public abstract class IdentityModuleFeature
{
    // The account page then offers it to a local account.
    internal virtual bool CanChangeEmail => false;

    // The users screen then offers it.
    internal virtual bool CanInvite => false;

    internal virtual bool CanResetTwoFactor => false;

    // Who reads the mail of an account can then choose its password.
    internal virtual bool CanResetPasswordByMail => false;

    // The sign-in then asks for the second step.
    internal virtual bool HasSecondStep => false;

    // The account page and the page of a user then offer it.
    internal virtual bool CanChangeLogins => false;

    internal virtual bool CanMerge => false;

    /// <summary>Registers the services of the feature.</summary>
    /// <param name="services">The services of the host.</param>
    /// <param name="configuration">The configuration of the host.</param>
    public virtual void Install(IServiceCollection services, IConfiguration configuration)
    {
    }

    /// <summary>Adds to the messaging of the module (its outbox), e.g. to queue mail.</summary>
    /// <param name="messaging">The messaging of the identity module.</param>
    public virtual void UseMessaging(ModuleMessagingBuilder messaging)
    {
    }

    /// <summary>Maps the endpoints of the feature, under the route group of the module.</summary>
    /// <param name="app">The route group of the identity module.</param>
    public virtual void MapEndpoints(IEndpointRouteBuilder app)
    {
    }
}
