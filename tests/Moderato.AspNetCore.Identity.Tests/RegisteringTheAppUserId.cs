using Microsoft.Extensions.DependencyInjection;
using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.Identity.Tests;

/// <summary>
/// The app user id is a strongly typed ID (<c>[StronglyTypedId]</c>): its catalog reaches the layers that read the
/// catalogs (EF Core, OpenAPI).
/// </summary>
public sealed class RegisteringTheAppUserId
{
    [Fact]
    public async Task AddModeratoIdentity_registers_the_catalog_with_the_app_user_id()
    {
        await using var app = await IdentityApp.StartAsync();

        Assert.Contains(IdentityStronglyTypedValues.Catalog, app.Services.GetServices<IStronglyTypedValueCatalog>());
    }
}
