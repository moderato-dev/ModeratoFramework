using Banking.Application.Accounts;
using Banking.Application.Contracts.Accounts.Requests;
using Banking.Application.Contracts;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.AspNetCore;
using Moderato.Settings.Abstractions;

namespace Banking.Api.Accounts;

public sealed class ChangeAccountLimitsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/settings/account-limits",
            (
                [FromBody] ChangeAccountLimitsRequest request,
                [FromServices] ChangeAccountLimitsHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(
                    new ChangeAccountLimitsCommand(SettingLayer.Tenant, request),
                    cancellationToken).ToNoContent(
                    error => error switch
                    {
                        SettingsErrors.Invalid e => Problems.Validation(e, nameof(request.MaxAccountsPerCustomer)),
                        SettingsErrors.OutsideLimit e => Problems.Validation(e, nameof(request.MaxAccountsPerCustomer)),
                        _ => Problems.From(error),
                    }))
           .WithName("ChangeAccountLimits")
           .WithSummary("Changes the account limits of this tenant.")
           .RequireAuthorization(BankingPermissions.SettingsManageTenant)
           .Audited("audit.account-limits.changed")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);
}
