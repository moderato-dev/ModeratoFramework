using System.Net;
using Microsoft.AspNetCore.Http;
using Moderato.AspNetCore.Bff;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.AspNetCore.Identity.Tests;

/// <summary>Someone with an app user in two tenants, both open in one browser (ADR-0064).</summary>
public sealed class BlockingAUserInOneTenant
{
    [Fact]
    public async Task Ends_only_the_session_in_that_tenant()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();
        await SignInAsync(browser, "teller", TestTenants.Acme);
        await SignInAsync(browser, "auditor", TestTenants.Globex);
        var blocked = await app.Users.FindByLoginAsync("persona", "teller", TestContext.Current.CancellationToken);

        await app.Users.UpdateAsync(blocked! with { IsEnabled = false }, TestContext.Current.CancellationToken);
        using var acme = await browser.FetchAsync($"{BffDefaults.UserPath}?in={TestTenants.Acme}");
        using var globex = await browser.FetchAsync($"{BffDefaults.UserPath}?in={TestTenants.Globex}");

        Assert.Equal(HttpStatusCode.Unauthorized, acme.StatusCode);
        Assert.Equal(HttpStatusCode.OK, globex.StatusCode);
    }

    [Fact]
    public async Task A_persona_of_another_tenant_is_refused()
    {
        await using var app = await StartAsync();
        using var browser = app.CreateBrowser();

        using var login = await browser.NavigateAsync(
            $"/bff/login?scheme=persona&persona=teller&tenant={TestTenants.Globex}");

        await login.AssertProblemAsync(HttpStatusCode.Forbidden, IdentityProblemCodes.SignInRefused);
    }

    private static Task<IdentityApp> StartAsync() => IdentityApp.StartAsync(
        identity => identity.AddPersonaSignIn(),
        new Dictionary<string, string?> { ["Moderato:Identity:RoleRefresh"] = "EveryRequest" },
        tenants: tenants => tenants.UseResolver<QueryTenantResolver>());

    private static async Task SignInAsync(Browser browser, string persona, string tenant)
    {
        using var login = await browser.NavigateAsync($"/bff/login?scheme=persona&persona={persona}&tenant={tenant}");
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
    }

#pragma warning disable CA1812 // Created by dependency injection.
    private sealed class QueryTenantResolver : ITenantResolver
#pragma warning restore CA1812
    {
        public ValueTask<TenantReference?> ResolveAsync(HttpContext context, CancellationToken cancellationToken) =>
            ValueTask.FromResult(
                context.Request.Query["in"].FirstOrDefault() is { } id ? TenantReference.ById(id) : null);
    }
}
