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
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Settings.Abstractions;

namespace Banking.Api.Accounts;

// <snippet:change-platform-settings-endpoint>
public sealed class ChangePlatformAccountLimitsEndpoint : IEndpoint
{
    public static void Map(IEndpointRouteBuilder app) =>
        app.MapPut("/platform/settings/account-limits",
            (
                [FromBody] ChangeAccountLimitsRequest request,
                [FromServices] ChangeAccountLimitsHandler handler,
                CancellationToken cancellationToken) =>
                handler.HandleAsync(
                    new ChangeAccountLimitsCommand(SettingLayer.Platform, request),
                    cancellationToken).ToNoContent(
                    error => error switch
                    {
                        SettingsErrors.Invalid e => Problems.Validation(e, nameof(request.MaxAccountsPerCustomer)),
                        SettingsErrors.OutsideLimit e => Problems.Validation(e, nameof(request.MaxAccountsPerCustomer)),
                        _ => Problems.From(error),
                    }))
           .WithName("ChangePlatformAccountLimits")
           .WithSummary("Changes the default account limits of every tenant.")
           .RequireAuthorization(BankingPermissions.SettingsManagePlatform)
           .SkipTenantResolution() // the platform layer belongs to no tenant
           .Audited("audit.account-limits.changed")
           .Produces(StatusCodes.Status204NoContent)
           .ProducesValidationProblem()
           .ProducesProblem(StatusCodes.Status409Conflict);
}
// </snippet:change-platform-settings-endpoint>
