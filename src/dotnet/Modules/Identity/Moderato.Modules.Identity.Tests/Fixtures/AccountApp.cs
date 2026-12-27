using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Files;
using Moderato.Files.FileSystem;
using Moderato.Jobs;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Modules.Files;
using Moderato.Modules.Identity.Contracts.Responses;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.Modules.Identity.Tests;

// Local accounts as the template wires them: no AddModeratoIdentity, no tenants, no roles managed in the app.
internal sealed class AccountApp(
    WebApplication app,
    FakeTimeProvider time,
    DirectoryInfo files
) : IAsyncDisposable
{
    public const string Password = "Correct-horse-1";

    private const string Account = "/api/moderato/identity/account";

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public IServiceProvider Services => app.Services;

    public FakeTimeProvider Time => time;

    public static async Task<AccountApp> StartAsync(
        string connectionString,
        Dictionary<string, string?>? passwords = null,
        Action<IdentityModuleBuilder>? identity = null,
        Action<WebApplicationBuilder>? host = null)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        var files = Directory.CreateTempSubdirectory("moderato-avatars-");
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(Settings(connectionString, files.FullName));
        builder.Configuration.AddInMemoryCollection(passwords ?? TestPepper.Settings);
        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddKeyedSingleton<IDistributedCache>(BffDefaults.SessionStoreKey, new FakeTimeCache(time));
        host?.Invoke(builder);
        AddServices(builder, identity);
        var app = builder.Build();
        app.UseModeratoProblemDetails();
        app.UseAuthentication();
        app.UseModeratoBff();
        app.UseModeratoCurrentUser();
        app.UseAuthorization();
        app.MapModeratoBff();
        app.MapGroup("").RequireBffCsrfHeader().MapModules();
        await app.StartAsync(Cancel);
        return new AccountApp(app, time, files);
    }

    public async Task AddLocalAccountAsync(string userName)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityModuleUser>>();
        var created = await users.CreateAsync(
            new IdentityModuleUser(userName) { DisplayName = "Ada", Email = userName },
            Password);
        Assert.True(created.Succeeded, string.Join(", ", created.Errors.Select(error => error.Code)));
    }

    public async Task<Browser> SignInAsync(string userName, string password = Password)
    {
        var browser = new Browser(app.GetTestServer(), time);
        using var identified = await browser.SendJsonAsync(
            HttpMethod.Post,
            $"{BffDefaults.SignInStepsPath}/identifier",
            new { userName, returnUrl = "/" });
        await identified.AssertStatusAsync(HttpStatusCode.OK);
        using var signedIn = await browser.SendJsonAsync(
            HttpMethod.Post,
            $"{BffDefaults.SignInStepsPath}/password",
            new { password });
        await signedIn.AssertStatusAsync(HttpStatusCode.OK);
        return browser;
    }

    public static Task<OwnAccountResponse> AccountOfAsync(Browser browser) =>
        ReadAsync<OwnAccountResponse>(browser, Account);

    public static Task<BffUserResponse> UserOfAsync(Browser browser) =>
        ReadAsync<BffUserResponse>(browser, BffDefaults.UserPath);

    public static Task<HttpResponseMessage> SendAsync(
        Browser browser,
        HttpMethod method,
        string path,
        object? body = null,
        long? version = null) =>
        browser.SendJsonAsync(method, Account + path, body, version);

    public static Task<HttpResponseMessage> SaveAsync(
        Browser browser,
        long version,
        string name = "Ada",
        string? language = null,
        string? timeZone = null,
        Dictionary<string, string?>? fields = null) =>
        SendAsync(
            browser,
            HttpMethod.Put,
            "/profile",
            new { name, language, timeZone, fields = fields ?? [] },
            version);

    public static async Task<Guid> UploadAvatarAsync(Browser browser, byte[] content)
    {
        using var started = await SendAsync(
            browser,
            HttpMethod.Post,
            "/avatar/upload",
            new { fileName = "ada.png", size = content.Length });
        await started.AssertStatusAsync(HttpStatusCode.OK);
        var fileId = (await started.JsonAsync()).GetProperty("fileId").GetGuid();
        using var sent = await browser.PutContentAsync($"{Account}/avatar/upload/{fileId}/content", content);
        await sent.AssertStatusAsync(HttpStatusCode.OK);
        for (var attempt = 0; attempt < 100 && await StateOfAsync(browser, fileId) != "Clean"; attempt++)
            await Task.Delay(50, Cancel);
        return fileId;
    }

    // What the outboxes hold now: the files module takes a file over with a message.
    public async Task RelayAsync()
    {
        for (var round = 0; round < 3; round++)
            await Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(Cancel);
    }

    public async ValueTask DisposeAsync()
    {
        await app.DisposeAsync();
        files.Delete(recursive: true);
    }

    private static async Task<string?> StateOfAsync(Browser browser, Guid fileId)
    {
        using var response = await SendAsync(browser, HttpMethod.Get, $"/avatar/upload/{fileId}");
        return (await response.JsonAsync()).GetProperty("state").GetString();
    }

    private static async Task<T> ReadAsync<T>(Browser browser, string path)
    {
        using var response = await browser.FetchAsync(path);
        await response.AssertStatusAsync(HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<T>(Cancel))!;
    }

    private static Dictionary<string, string?> Settings(string connectionString, string root) =>
        new()
        {
            ["Moderato:Bff:Authority"] = "https://login.example.test",
            ["Moderato:Bff:ClientId"] = "app",
            ["ConnectionStrings:Default"] = connectionString,
            ["Moderato:Files:ContainerCreation"] = "Create",
            ["Moderato:Files:Containers:avatars:Delivery"] = "Stream",
            ["Moderato:Files:Containers:uploads:Delivery"] = "Stream",
            ["Moderato:Files:Containers:quarantine:Delivery"] = "Stream",
            ["Moderato:Files:FileSystem:RootPath"] = root,
            ["Moderato:Files:Uploads:MaxSize"] = "5000000",
            ["Moderato:Files:Uploads:AllowedExtensions:0"] = "png",
            ["Moderato:Files:Uploads:AllowedExtensions:1"] = "jpg",
            ["Moderato:Files:Uploads:AllowedExtensions:2"] = "jpeg",
            ["Moderato:Files:Uploads:AllowedExtensions:3"] = "webp",
        };

    private static void AddServices(WebApplicationBuilder builder, Action<IdentityModuleBuilder>? configure)
    {
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddAuthorization();
        builder.Services.AddModeratoCurrentUser();
        builder.AddModeratoBff();
        builder.AddMessagingWithoutRelay();
        builder.Services.AddModeratoETags();
        builder.Services.AddModeratoJobs(jobs => jobs.UseInMemory());
        builder.Services.Configure<RequestLocalizationOptions>(
            localization => localization.AddSupportedUICultures("en", "nl"));
        builder.AddModeratoFiles(files => files.UseFileSystem().UseNoScanner());
        builder.AddFilesModule(files => files.UsedBy("identity").UseSqlServerConnectionString("Default"));
        builder.AddIdentityModule(identity =>
        {
            identity.UseSqlServerConnectionString("Default").AddAccountPage(account => account
                .AllowAvatars()
                .AddProfileField("jobTitle", "Job title", maxLength: 20, isRequired: true));
            configure?.Invoke(identity);
        });
        builder.AddModeratoBffLocalSignIn<IdentityModuleUser>();
    }
}
