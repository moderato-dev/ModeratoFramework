using Banking.Application.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;

namespace Banking.Api;

public static class BankingPolicies
{
    public const string AccountsReadOrReadOwn = "banking.accounts.read-or-read-own";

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
