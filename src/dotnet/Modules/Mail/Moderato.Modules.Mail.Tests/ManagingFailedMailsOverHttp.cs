using Moderato.Modules.Mail.Infrastructure.Database;
using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Mail.Abstractions;
using Moderato.Mail.Messaging;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.Mail.Application;
using Moderato.Modules.Mail.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Mail.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ManagingFailedMailsOverHttp(
    MailDatabase database
) : IClassFixture<MailDatabase>,
    IAsyncLifetime
{
    private const string Failed = "/api/moderato/mail/failed";

    private static readonly Guid Acme = Guid.Parse(TestTenants.Acme);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => new(database.ExecuteAsync("DELETE FROM mail.FailedMails;"));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_platform_admin_manages_the_failed_mails_of_no_tenant_only()
    {
        await using var app = await StartAsync();
        await FailAsync(app, "app.for-acme", Acme);
        await FailAsync(app, "app.first", tenantId: null);
        await FailAsync(app, "app.second", tenantId: null);
        using var platform = app.CreateClientAs(PlatformAdmin(MailPermissions.ManageFailed));
        using var tenant = app.CreateClientAs(
            user => user.InTenant(TestTenants.Acme).WithPermissions(MailPermissions.ManageFailed));

        var seen = await ListAsync(platform);
        var ofAcme = Assert.Single(await ListAsync(tenant));
        var first = seen.Single(mail => mail.Template == "app.first");
        var second = seen.Single(mail => mail.Template == "app.second");
        using var otherSentAgain = await platform.PostAsync(SendAgain(ofAcme.Id), content: null, Cancel);
        using var otherDeleted = await tenant.DeleteAsync(Delete(first.Id), Cancel);
        using var sentAgain = await platform.PostAsync(SendAgain(first.Id), content: null, Cancel);
        using var deleted = await platform.DeleteAsync(Delete(second.Id), Cancel);

        Assert.Equal(2, seen.Count);
        Assert.Equal("app.for-acme", ofAcme.Template);
        await otherSentAgain.AssertStatusAsync(HttpStatusCode.NotFound);
        await otherDeleted.AssertStatusAsync(HttpStatusCode.NotFound);
        await sentAgain.AssertStatusAsync(HttpStatusCode.NoContent);
        await deleted.AssertStatusAsync(HttpStatusCode.NoContent);
        Assert.Empty(await ListAsync(platform));
        Assert.Single(await ListAsync(tenant));
    }

    [Fact]
    public async Task A_user_without_a_tenant_needs_the_right()
    {
        await using var app = await StartAsync();
        using var platform = app.CreateClientAs(PlatformAdmin());

        using var refused = await platform.GetAsync(new Uri(Failed, UriKind.Relative), Cancel);

        await refused.AssertStatusAsync(HttpStatusCode.Forbidden);
    }

    private static TestUser PlatformAdmin(params string[] permissions) =>
        TestUser.Default.WithPermissions(permissions);

    private static Uri SendAgain(Guid id) => new($"{Failed}/{id}/send-again", UriKind.Relative);

    private static Uri Delete(Guid id) => new($"{Failed}/{id}", UriKind.Relative);

    private static async Task<IReadOnlyList<FailedMailItem>> ListAsync(HttpClient client)
    {
        using var response = await client.GetAsync(new Uri(Failed, UriKind.Relative), Cancel);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<PagedResult<FailedMailItem>>(Cancel))!.Items;
    }

    private static async Task FailAsync(ModuleHost app, string template, Guid? tenantId)
    {
        await using var scope = app.Services.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<FailedMails>()
            .AddAsync(template, "Rejected.", tenantId, "payload", Cancel);
    }

    private Task<ModuleHost> StartAsync() => ModuleHostBuilder.For<SalesModule>()
        .WithTenants(TestTenants.Acme)
        .WithConnectionString("Mail", database.ConnectionString)
        .WithSetting("Moderato:Mail:AppName", "Test")
        .WithSetting("Moderato:Mail:AppUrl", "https://app.test")
        .WithSetting("Moderato:Mail:System:Address", "noreply@app.test")
        .ConfigureHost(builder =>
        {
            builder.AddMailModule(mail => mail.UsedBy("sales").UseSqlServerConnectionString("Mail"));
            builder.Services.AddSingleton<IMailTransport, NoTransport>();
            builder.Services.AddMessaging("sales", m =>
            {
                m.UseMail<SalesModule>();
                m.UseEntityFrameworkOutbox<MailDbContext>();
            });
        })
        .StartAsync(Cancel);

    private sealed class SalesModule : IModule
    {
        public string Name => "sales";

        public void Install(IServiceCollection services, IConfiguration configuration)
        {
        }
    }

    private sealed class NoTransport : IMailTransport
    {
        public string Provider => "test";

        public bool IsDevCatcher => true;

        public Task SendAsync(OutgoingMail mail, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
