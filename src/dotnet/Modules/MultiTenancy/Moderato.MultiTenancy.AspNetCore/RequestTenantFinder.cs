using Microsoft.AspNetCore.Http;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.MultiTenancy.AspNetCore;

/// <summary>Asks every <see cref="ITenantResolver"/> of the app which tenant a request names, for middleware that runs
/// before the tenant context is set (sign-in). It says nothing about the user. Scoped.</summary>
/// <param name="resolvers">The resolvers the app chose.</param>
/// <param name="catalog">The known tenants.</param>
public sealed class RequestTenantFinder(
    IEnumerable<ITenantResolver> resolvers,
    ITenantCatalog catalog
)
{
    /// <summary>Finds the tenant; a request that names no tenant is no problem.</summary>
    /// <param name="context">The request.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    public async ValueTask<RequestTenant> FindAsync(HttpContext context, CancellationToken cancellationToken)
    {
        var named = await FindAsync(resolvers, context, cancellationToken);
        if (named is not { Tenant: null, ProblemCode: null }
            || context.Features.Get<CredentialTenantFeature>() is not { } credential)
            return named;

        return await LookUpAsync(TenantReference.ById(credential.TenantId), cancellationToken) is { } tenant
            ? new RequestTenant { Tenant = tenant }
            : new RequestTenant { ProblemCode = TenancyProblemCodes.TenantUnknown };
    }

    internal ValueTask<RequestTenant> FindInAddressAsync(HttpContext context, CancellationToken cancellationToken) =>
        FindAsync(resolvers.Where(resolver => resolver.IsAddress), context, cancellationToken);

    private async ValueTask<RequestTenant> FindAsync(
        IEnumerable<ITenantResolver> asked,
        HttpContext context,
        CancellationToken cancellationToken)
    {
        TenantInfo? found = null;
        string? renamedUrl = null;
        var isConflict = false;
        foreach (var resolver in asked)
        {
            if (await resolver.ResolveAsync(context, cancellationToken) is not { } reference)
                continue;

            if (await LookUpAsync(reference, cancellationToken) is not { } tenant)
                return new RequestTenant { ProblemCode = TenancyProblemCodes.TenantUnknown };

            isConflict |= found is not null && found.Id != tenant.Id;
            found = tenant;
            if (reference is { IsSlug: true, RenamedUrl: { } url } && reference.Value != tenant.Slug.Value)
                renamedUrl ??= url(tenant.Slug);
        }

        return isConflict
            ? new RequestTenant { ProblemCode = TenancyProblemCodes.TenantConflict }
            : new RequestTenant { Tenant = found, RedirectTo = renamedUrl };
    }

    private async Task<TenantInfo?> LookUpAsync(TenantReference reference, CancellationToken cancellationToken)
    {
        if (reference.IsSlug)
        {
            return TenantSlug.TryParse(reference.Value, null, out var slug)
                ? await catalog.FindBySlugAsync(slug, cancellationToken)
                : null;
        }

        return TenantId.TryParse(reference.Value, null, out var id)
            ? await catalog.FindAsync(id, cancellationToken)
            : null;
    }
}

/// <summary>The answer of <see cref="RequestTenantFinder"/>.</summary>
public sealed class RequestTenant
{
    /// <summary>The tenant the request names; <see langword="null"/> when it names none, or with a
    /// <see cref="ProblemCode"/>.</summary>
    public TenantInfo? Tenant { get; init; }

    /// <summary><see cref="TenancyProblemCodes.TenantUnknown"/> or <see cref="TenancyProblemCodes.TenantConflict"/>;
    /// <see langword="null"/> when nothing is wrong.</summary>
    public string? ProblemCode { get; init; }

    /// <summary>The same URL with the tenant's current slug, when the request has a former one.</summary>
    public string? RedirectTo { get; init; }
}
