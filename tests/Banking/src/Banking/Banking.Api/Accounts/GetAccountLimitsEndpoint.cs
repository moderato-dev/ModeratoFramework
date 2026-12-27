using Banking.Application.Accounts;
using Banking.Application.Contracts.Accounts.Responses;
using Banking.Application.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;

namespace Banking.Api.Accounts;

public sealed class GetAccountLimitsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapGetAndHead("/settings/account-limits",
            async (
                [FromServices] GetAccountLimitsHandler handler,
                CancellationToken cancellationToken) =>
                TypedResults.Ok(await handler.HandleAsync(new GetAccountLimitsQuery(), cancellationToken)))
           .WithName("GetAccountLimits")
           .WithSummary("Reads the account limits that apply to this tenant.")
           .RequireAuthorization(BankingPermissions.SettingsManageTenant)
           .Produces<AccountLimitsResponse>();
}
