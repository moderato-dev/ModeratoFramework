using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.Identity;
using Moderato.AspNetCore.MultiTenancy;
using Moderato.AspNetCore.OpenApi;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.Files;
using Moderato.Files.FileSystem;
using Moderato.Modules.Files;
using Moderato.Modules.Identity.AccountMail;
using Moderato.Modules.Identity.Passkeys;
using Moderato.Modules.Identity.TwoFactor;
using Moderato.Modules.Identity.Contracts;
using Moderato.Units;
using Moderato.Units.Abstractions;

namespace Moderato.Modules.Identity.Tests;

public sealed class DescribingTheApi
{
    private const string Rewrite = "MODERATO_WRITE_OPENAPI";

    // The client of @moderato-dev/module-identity is generated from this file.
    [Fact]
    public async Task The_document_of_the_modules_frontend_is_up_to_date()
    {
        var file = Path.Combine(RepositoryRoot(), "src/dotnet/Modules/Identity/web/openapi/identity.json");
        await using var app = Build();
        await app.StartAsync(TestContext.Current.CancellationToken);

        var served = await OpenApiDocuments.GetJsonAsync(
            app.Services,
            cancellationToken: TestContext.Current.CancellationToken);

        if (Environment.GetEnvironmentVariable(Rewrite) == "1")
            await File.WriteAllTextAsync(file, served, TestContext.Current.CancellationToken);
        var written = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
        Assert.True(
            JsonNode.DeepEquals(JsonNode.Parse(written), JsonNode.Parse(served)),
            $"The API of the identity module changed. Run this test with {Rewrite}=1, then `pnpm --filter "
            + "@moderato-dev/module-identity run generate`.");
    }

    // With own roles, units, avatars and account mails: every endpoint the module can have.
    private static WebApplication Build()
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Moderato:Bff:Authority"] = "https://login.example.test",
            ["Moderato:Bff:ClientId"] = "app",
            ["Moderato:MultiTenancy:Tenants:0:Id"] = TestTenants.Acme,
            ["Moderato:MultiTenancy:Tenants:0:Slug"] = "acme",
            ["Moderato:MultiTenancy:Tenants:0:Name"] = "Acme",
            ["ConnectionStrings:Default"] = "Server=none",
            ["Moderato:Files:ContainerCreation"] = "Create",
            ["Moderato:Files:Containers:avatars:Delivery"] = "Stream",
            ["Moderato:Files:Containers:uploads:Delivery"] = "Stream",
            ["Moderato:Files:Containers:quarantine:Delivery"] = "Stream",
            ["Moderato:Files:FileSystem:RootPath"] = Path.GetTempPath(),
            ["Moderato:Files:Uploads:MaxSize"] = "5000000",
            ["Moderato:Files:Uploads:AllowedExtensions:0"] = "png",
        });
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoETags();
        builder.AddModeratoBff();
        builder.Services.AddAuthorization();
        builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddModeratoUnits();
        builder.Services.AddSingleton<IUnitTree, DistrictAndBranch>();
        builder.Services.AddOpenApi("v1", options => options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "Moderato.Modules.Identity";
            return Task.CompletedTask;
        }));
        builder.Services.AddModeratoOpenApi();
        builder.AddModeratoMessaging(
            messaging => messaging.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));
        builder.AddModeratoFiles(files => files.UseFileSystem().UseNoScanner());
        builder.AddFilesModule(files => files.UsedBy("identity").UseSqlServerConnectionString("Default"));
        builder.AddIdentityModule(identity => identity
            .UseSqlServer("Server=none")
            .UseUsersPerTenant()
            .AddAccountPage(account => account.AllowAvatars())
            .AddAccountMails()
            .AddTwoFactor("Test", ways => ways.UseRecoveryCodes().UseAdministratorReset().UseMailReset())
            .AddPasskeys(PasskeyUse.SignIn)
            .AddInvitations(InvitationAcceptance.OnlyInvitedAddress)
            .AddLoginLinks(links => links.AllowMerging())
            .ManageRoles(roles => roles.UseTenantAdminRole("admin").AllowOwnRoles(RoleLevels.Tenant)));
        builder.AddModeratoIdentity(identity => identity
            .WhenEmailIsKnown(BffDefaults.OpenIdConnectScheme, KnownEmailLinking.Refuse)
            .AddRole("admin", RoleLevels.Tenant, [.. IdentityPermissions.All]));
        builder.AddModeratoSignInRequirements(requirements => requirements.LetTenantsRequireMore());
        var app = builder.Build();
        app.MapModules();
        return app;
    }

    private static string RepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "Moderato.slnx")))
            folder = folder.Parent;
        return folder?.FullName ?? throw new InvalidOperationException("Moderato.slnx is not above the test output.");
    }
}
