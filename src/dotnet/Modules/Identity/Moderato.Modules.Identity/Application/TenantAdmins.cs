using System.Net.Mail;
using System.Security.Claims;
using System.Text;
using Moderato.AspNetCore.Identity;
using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class TenantAdmins(
    IRoleAssignmentStore assignments,
    INamedAdminStore named,
    ManagedRoles settings,
    ITenantContext tenant
) : ITenantAdmins,
    IFirstTenantAdmin
{
    public async Task<Result<AddTenantAdminError>> AddAsync(Guid appUserId, CancellationToken cancellationToken)
    {
        _ = tenant.RequiredTenantId;
        var saved = await assignments.AssignAsync(
            appUserId,
            settings.TenantAdminRole!,
            unitId: null,
            cancellationToken);
        return saved.IsSuccess ? new Success() : saved.Error switch
        {
            UserNotFoundError e => (AddTenantAdminError)e,
            TooManyRolesError e => (AddTenantAdminError)e,
            LastTenantAdminError => throw new InvalidOperationException("Adding a tenant admin takes none away."),
        };
    }

    public async Task<Result<InvalidAdminEmailError>> NameFirstAsync(string email, CancellationToken cancellationToken)
    {
        _ = tenant.RequiredTenantId;
        var address = email?.Trim() ?? "";
        if (address.Length > StringLengths.Default
            || !MailAddress.TryCreate(address, out var parsed)
            || parsed.Address != address)
        {
            return new InvalidAdminEmailError();
        }

        await named.SaveAsync(address, cancellationToken);
        return new Success();
    }

    public async ValueTask<bool> IsNamedAsync(ClaimsPrincipal signIn, CancellationToken ct) =>
        tenant.TenantId is not null
        && signIn.FindFirst("email")?.Value is { Length: > 0 } email
        && IsVerified(signIn)
        && await named.FindEmailAsync(ct) is { } address
        && IsSame(address, email);

    public async ValueTask ClaimAsync(AppUserId user, CancellationToken ct)
    {
        var added = await AddAsync(user.Value, ct);
        if (added.IsFailure)
            throw new InvalidOperationException($"The named tenant admin did not get the role: {added.Error}");
    }

    // xms_edov: Entra ID's own claim, the owner of the domain verified the address; it sends no email_verified.
    private static bool IsVerified(ClaimsPrincipal signIn) =>
        IsTrue(signIn.FindFirst("email_verified")?.Value) || IsTrue(signIn.FindFirst("xms_edov")?.Value);

    private static bool IsTrue(string? value) =>
        value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    // Only ASCII letters ignore case: Unicode folding would make different mailboxes equal.
    private static bool IsSame(string address, string email) =>
        string.Equals(address, email, StringComparison.Ordinal) || Ascii.EqualsIgnoreCase(address, email);
}
