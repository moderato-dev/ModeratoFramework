using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Authorization.Tests.Fixtures;
using Moderato.Context;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Authorization.Tests;

/// <summary>
/// A handler checks <c>ICurrentUser.Principal</c>: the request's principal over HTTP, a system actor in a message or
/// job (ADR-0068). The permissions of the user are checked over HTTP, before the message is sent or the job planned.
/// </summary>
public sealed class AuthorizingAlikeOverEveryEdge : IDisposable
{
    private readonly ServiceProvider _provider = new ServiceCollection()
        .AddLogging()
        .AddModeratoContext()
        .AddScoped<TenantContextAccessor>()
        .AddAuthorizationCore()
        .AddSystemActorAuthorization()
        .AddSingleton<IAuthorizationHandler, DocumentAuthorizationHandler>()
        .BuildServiceProvider(validateScopes: true);

    public void Dispose() => _provider.Dispose();

    [Theory]
    [InlineData("object-42", true)]
    [InlineData("subject-42", false)]
    public async Task Reads_the_owner_from_the_user_id_claim_of_the_app(string owner, bool isAllowed)
    {
        using var request = _provider.CreateScope();
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "subject-42"), new Claim("oid", "object-42")], "Bearer"));
        request.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set("object-42", principal);

        Assert.Equal(isAllowed, await CanReadAsync(request.ServiceProvider, new Document(owner)));
    }

    [Theory]
    [InlineData("alice", true, false)]
    [InlineData("staff-1", true, true)]
    [InlineData("bob", false, false)]
    public async Task Allows_the_work_behind_a_request_because_permissions_do_not_travel(
        string userId,
        bool isAllowedOverHttp,
        bool isStaff)
    {
        var document = new Document("alice");
        using var request = _provider.CreateScope();
        Claim[] permissions = isStaff
            ? [new Claim(ModeratoClaimTypes.Permission, DocumentAuthorizationHandler.ReadEvery)]
            : [];
        request.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set(
            userId,
            new ClaimsPrincipal(
                new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, userId), .. permissions], "Cookies")));
        var headers = request.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();

        using var job = _provider.CreateScope();
        using var restored = job.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(
            headers,
            job.ServiceProvider);
        job.ServiceProvider.GetRequiredService<CurrentUserAccessor>().RunAsSystem(SystemActors.Job("docs.export"));

        Assert.Equal(isAllowedOverHttp, await CanReadAsync(request.ServiceProvider, document));
        Assert.True(await CanReadAsync(job.ServiceProvider, document));
    }

    [Fact]
    public async Task Allows_system_work_that_nobody_triggered()
    {
        using var scope = _provider.CreateScope();
        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().RunAsSystem(SystemActors.Integration("github"));

        Assert.True(await CanReadAsync(scope.ServiceProvider, new Document("alice")));
    }

    [Theory]
    [InlineData("documents.read", true)]
    [InlineData("tenants.create", false)]
    public async Task Allows_a_permission_policy_to_a_system_actor_except_to_manage_tenants(
        string permission,
        bool isAllowed)
    {
        using var scope = _provider.CreateScope();
        var actor = scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>();
        actor.RunAsSystem(SystemActors.Job("docs.export"));
        var policy = new AuthorizationPolicyBuilder().RequireClaim(ModeratoClaimTypes.Permission, permission).Build();

        var result = await scope.ServiceProvider.GetRequiredService<IAuthorizationService>().AuthorizeAsync(
            actor.Principal,
            policy);

        Assert.Equal(isAllowed, result.Succeeded);
    }

    [Fact]
    public async Task Denies_a_system_actor_in_another_tenant()
    {
        using var acme = _provider.CreateScope();
        using var globex = _provider.CreateScope();
        acme.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(TestTenants.Acme, null));
        globex.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(
            TenantId.Parse(TestTenants.Globex, null));
        var actor = acme.ServiceProvider.GetRequiredService<CurrentUserAccessor>();
        actor.RunAsSystem(SystemActors.Job("docs.export"));
        globex.ServiceProvider.GetRequiredService<CurrentUserAccessor>().RunAsSystem(SystemActors.Job("docs.export"));

        var isAllowed = await globex.ServiceProvider.GetRequiredService<IAuthorizationService>()
            .CanAsync(actor.Principal, new Document("alice"), DocumentOperations.Read);

        Assert.False(isAllowed);
    }

    [Fact]
    public async Task Denies_an_anonymous_caller()
    {
        using var scope = _provider.CreateScope();

        Assert.False(await CanReadAsync(scope.ServiceProvider, new Document("alice")));
    }

    [Fact]
    public async Task Denies_a_token_that_claims_to_be_a_system_actor()
    {
        using var scope = _provider.CreateScope();
        var forged = new ClaimsPrincipal(
            new ClaimsIdentity([new Claim("moderato:system-actor", SystemActors.Migrator)], "Bearer"));
        scope.ServiceProvider.GetRequiredService<CurrentUserAccessor>().Set("mallory", forged);

        Assert.False(await CanReadAsync(scope.ServiceProvider, new Document("alice")));
    }

    private static Task<bool> CanReadAsync(IServiceProvider scope, Document document) =>
        scope.GetRequiredService<IAuthorizationService>()
            .CanAsync(scope.GetRequiredService<ICurrentUser>().Principal, document, DocumentOperations.Read);
}
