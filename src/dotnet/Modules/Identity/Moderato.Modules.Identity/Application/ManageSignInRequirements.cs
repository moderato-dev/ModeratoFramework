using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.Auditing.Abstractions;
using Moderato.Modules.Identity.Contracts.Requests;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Contracts;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Results;
using Moderato.Settings.Abstractions;

namespace Moderato.Modules.Identity.Application;

internal union ChangeSignInRequirementsError(
    UnknownRolesError,
    SignInRequirementFixedError,
    ChangeSettingsError);

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class ManageSignInRequirements(
    RoleCatalog catalog,
    SignInRequirements requirements,
    ISettingsWriter settings,
    IServiceProvider services,
    IAuditScopeFactory audits
)
{
    private TenantId? Tenant => services.GetService<ITenantContext>()?.TenantId;

    public bool CanChange => catalog.IsHeld(
        Tenant is null ? BffPermissions.SettingsManagePlatform : BffPermissions.SettingsManageTenant);

    public async Task<SignInRequirementsResponse> ReadAsync(CancellationToken cancellationToken)
    {
        var above = requirements.SecondStepRolesAbove(Tenant);
        var all = requirements.SecondStepRoles(Tenant);
        return new SignInRequirementsResponse
        {
            Roles =
            [
                .. (await catalog.GetAllAsync(cancellationToken)).Select(role => new RoleSignInRequirement
                {
                    Role = role.Key,
                    Name = role.Name,
                    HasSecondStep = all.Contains(role.Key),
                    IsFixed = above.Contains(role.Key),
                }),
            ],
        };
    }

    // Only what is asked on top is stored: a requirement of the app stays, whatever is stored.
    public async Task<Result<ChangeSignInRequirementsError>> ChangeAsync(
        ChangeSignInRequirementsRequest request,
        CancellationToken cancellationToken)
    {
        using var audit = audits.Begin("audit.identity.sign-in-requirements-changed");

        var known = (await catalog.GetAllAsync(cancellationToken)).Select(role => role.Key).ToList();
        string[] unknown = [.. request.SecondStepRoles.Except(known, StringComparer.Ordinal)];
        if (unknown.Length > 0)
            return new UnknownRolesError(unknown);

        var above = requirements.SecondStepRolesAbove(Tenant);
        string[] leftOut = [.. known.Where(above.Contains).Except(request.SecondStepRoles, StringComparer.Ordinal)];
        if (leftOut.Length > 0)
            return new SignInRequirementFixedError(leftOut);

        string[] added = [.. request.SecondStepRoles.Distinct(StringComparer.Ordinal).Where(r => !above.Contains(r))];
        var saved = await settings.ChangeAsync<SignInRequirementSettings>(
            Tenant is null ? SettingLayer.Platform : SettingLayer.Tenant,
            change => change.Set(s => s.SecondStepRoles, added),
            cancellationToken);
        return saved.IsSuccess ? new Success() : saved.Failure;
    }
}
