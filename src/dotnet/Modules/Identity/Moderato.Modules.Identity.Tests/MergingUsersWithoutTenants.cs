using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.Identity.Tests;
using Moderato.Mail;
using Moderato.Mail.Abstractions;
using Moderato.Modules.Identity.AccountMail;
using Moderato.Modules.Identity.Infrastructure.Database;

namespace Moderato.Modules.Identity.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MergingUsersWithoutTenants(
    IdentityDatabase database
) : IClassFixture<IdentityDatabase>
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Logins_and_roles_move_and_the_applications_of_the_retired_user_end()
    {
        var ended = new EndedUsers();
        await using var app = await StartAsync(ended);
        var surviving = await CreateAsync(app, "surviving", "auditor");
        var merged = await CreateAsync(app, "merged", "auditor", "teller");
        await using var scope = app.Services.CreateAsyncScope();

        Assert.True(await scope.ServiceProvider.GetRequiredService<IAppUserMerger>()
            .MergeAsync(surviving, merged, Cancel));

        await using var after = app.Services.CreateAsyncScope();
        var user = await after.ServiceProvider.GetRequiredService<IAppUserStore>()
            .FindByLoginAsync("test", "merged", Cancel);
        Assert.Equal(surviving, user?.Id);
        Assert.Equal(["auditor", "teller"], user!.Roles.Order(StringComparer.Ordinal));
        Assert.Equal([merged], ended.Users);
    }

    [Fact]
    public async Task Of_two_merges_of_the_same_user_at_the_same_moment_one_wins()
    {
        await using var app = await StartAsync(new EndedUsers());
        var merged = await CreateAsync(app, "wanted");
        var first = await CreateAsync(app, "first");
        var second = await CreateAsync(app, "second");

        var results = await Task.WhenAll(new[] { first, second }.Select(surviving => Task.Run(async () =>
        {
            await using var scope = app.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<IAppUserMerger>()
                .MergeAsync(surviving, merged, Cancel);
        }, Cancel)));

        Assert.Single(results, isMerged => isMerged);
        await using var after = app.Services.CreateAsyncScope();
        Assert.Equal(1, await after.ServiceProvider.GetRequiredService<IdentityModuleDbContext>().UserLogins
            .CountAsync(login => login.ProviderKey == "wanted", Cancel));
    }

    private static async Task<AppUserId> CreateAsync(IdentityApp app, string key, params string[] roles)
    {
        await using var scope = app.Services.CreateAsyncScope();
        var user = new AppUser(AppUserId.New(app.Time), key) { Roles = roles };
        Assert.True(await scope.ServiceProvider.GetRequiredService<IAppUserStore>()
            .CreateAsync(user, new UserLoginInfo("test", key, null), Cancel));
        return user.Id;
    }

    private Task<IdentityApp> StartAsync(EndedUsers ended) => IdentityApp.StartAsync(
        isMultiTenant: false,
        settings: new Dictionary<string, string?>
        {
            ["Moderato:Mail:AppName"] = "Test",
            ["Moderato:Mail:AppUrl"] = "https://app.test",
            ["Moderato:Mail:System:Address"] = "noreply@app.test",
        },
        store: builder =>
        {
            builder.AddMessagingWithoutRelay();
            builder.Services.AddModeratoMail(builder.Configuration);
            builder.AddIdentityModule(module => module
                .UseSqlServer(database.Database.ConnectionString)
                .AddLoginLinks(links => links.AllowMerging()));
            builder.Services.AddSingleton<IMailVault, OpenedMail>();
            builder.Services.AddSingleton<IMailTransport, NoTransport>();
            builder.Services.AddSingleton<IUserAccessEnder>(ended);
        });

    private sealed class EndedUsers : IUserAccessEnder
    {
        public List<AppUserId> Users { get; } = [];

        public Task EndAsync(AppUserId user, CancellationToken ct)
        {
            Users.Add(user);
            return Task.CompletedTask;
        }
    }
}
