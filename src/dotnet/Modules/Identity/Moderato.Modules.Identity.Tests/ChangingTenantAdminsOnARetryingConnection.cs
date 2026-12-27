using Moderato.Modules.Identity.Infrastructure.Database;
using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ChangingTenantAdminsOnARetryingConnection(
    PerTenantIdentityDatabase database
) : IClassFixture<PerTenantIdentityDatabase>
{
    [Theory]
    [InlineData(FailingStep.Save)]
    [InlineData(FailingStep.Commit)]
    public async Task A_change_that_fails_once_is_reported_and_stores_nothing(FailingStep step)
    {
        var failure = new FailsOnce(step);
        await using var app = await RolesApp.StartAsync(
            database.Database.ConnectionString,
            database: options => options
                .UseSqlServer(sql => sql.EnableRetryOnFailure())
                .AddInterceptors(failure));
        using var admin = await app.SignInAsync($"retry-admin-{step}", TestTenants.Acme, "admin");
        using var other = await app.SignInAsync($"retry-other-{step}", TestTenants.Acme, "admin");
        var messages = await CountMessagesAsync(app);

        failure.Arm();
        using var disabled = await admin.SwitchUserAsync(other.Id, "disable");
        failure.Arm();
        using var removed = await admin.RemoveAsync(other.Id, "admin");

        await disabled.AssertStatusAsync(HttpStatusCode.InternalServerError);
        await removed.AssertStatusAsync(HttpStatusCode.InternalServerError);
        Assert.Equal(HttpStatusCode.OK, await other.MeAsync());
        Assert.Equal(["admin"], await admin.RolesOfAsync(other.Id));
        Assert.Equal(messages, await CountMessagesAsync(app));

        using var again = await admin.SwitchUserAsync(other.Id, "disable");
        await again.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.NotEqual(HttpStatusCode.OK, await other.MeAsync());
    }

    private static async Task<int> CountMessagesAsync(RolesApp app)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().Database
            .SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [identity].OutboxMessages")
            .SingleAsync(TestContext.Current.CancellationToken);
    }
}
