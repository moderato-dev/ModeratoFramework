using Banking.Application.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;

namespace Banking.Api;

/// <summary>Policies beyond one permission each (those come from <c>AddPermissions</c>).</summary>
public static class BankingPolicies
{
    /// <summary>
    /// Staff (<c>banking.accounts.read</c>) or a holder (<c>banking.accounts.read-own</c>); the handler narrows the
    /// holder.
    /// </summary>
    public const string AccountsReadOrReadOwn = "banking.accounts.read-or-read-own";

    /// <summary>Adds the module's composite policies, on the configured permission claim type.</summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services, for chaining.</returns>
    public static IServiceCollection AddBankingPolicies(this IServiceCollection services)
    {
        services.AddOptions<AuthorizationOptions>().Configure<IOptions<PermissionOptions>>((
            authorization,
            permissions) =>
            authorization.AddPolicy(AccountsReadOrReadOwn, policy => policy
                .RequireAuthenticatedUser()
                .RequireClaim(
                    permissions.Value.ClaimType,
                    BankingPermissions.AccountsRead,
                    BankingPermissions.AccountsReadOwn)));
        return services;
    }
}
