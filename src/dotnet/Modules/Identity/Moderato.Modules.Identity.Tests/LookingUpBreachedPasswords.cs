using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.Tests;

public sealed class LookingUpBreachedPasswords
{
    private const string Password = "Correct-horse-1";

    private static readonly string Hash =
#pragma warning disable CA5350 // What the service is keyed by.
        Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(Password)));
#pragma warning restore CA5350

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Without_a_choice_nothing_is_checked()
    {
        await using var services = Build(_ => { }).BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();

        Assert.IsType<PasswordValidator<IdentityModuleUser>>(Assert.Single(
            scope.ServiceProvider.GetServices<IPasswordValidator<IdentityModuleUser>>()));
        Assert.Throws<ArgumentException>(() => Build(identity => identity.RefuseBreachedPasswords(_ => { })));
    }

    [Theory]
    [InlineData("P@ssw0rd", true)]
    [InlineData(Password, false)]
    public async Task The_list_inside_the_app_knows_the_most_used_passwords(string password, bool isKnown)
    {
        await using var services = Build(identity => identity.RefuseBreachedPasswords(b => b.UseCommonPasswords()))
            .BuildServiceProvider();

        Assert.Equal(isKnown, await IsRefusedAsync(services, password));
    }

    [Theory]
    [InlineData(3, true)]
    [InlineData(0, false)]
    public async Task Have_I_Been_Pwned_gets_five_characters_of_the_hash_and_nothing_else(int seen, bool isKnown)
    {
        await using var service = await FakeService.StartAsync($"{new string('0', 35)}:9\r\n{Hash[5..]}:{seen}");
        using var logs = new Logs();
        var activities = new ConcurrentQueue<string>();
        using var listener = Listen(activities);
        await using var services = Online(service.Address, logs);

        using (new Activity("change password").Start())
            Assert.Equal(isKnown, await IsRefusedAsync(services, Password));

        var request = Assert.Single(service.Requests);
        Assert.Equal(("GET", $"/range/{Hash[..5]}", 0L), (request.Method, request.Target, request.Length));
        Assert.Equal(["Add-Padding", "Host", "User-Agent"], request.Headers.Order(StringComparer.Ordinal));
        Assert.DoesNotContain(activities, activity => activity.Contains(Hash[..5], StringComparison.Ordinal));
        Assert.DoesNotContain(
            logs.Messages,
            message => message.Contains(Hash[..5], StringComparison.OrdinalIgnoreCase)
                || message.Contains(Password, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_service_that_does_not_answer_lets_the_password_through_with_a_warning()
    {
        await using var service = await FakeService.StartAsync("", StatusCodes.Status503ServiceUnavailable);
        using var logs = new Logs();
        await using var failing = Online(service.Address, logs);
        await using var unreachable = Online("http://127.0.0.1:1/", logs);

        Assert.False(await IsRefusedAsync(failing, Password));
        Assert.False(await IsRefusedAsync(unreachable, Password));

        var warnings = logs.Messages.Where(message => message.Contains("did not answer", StringComparison.Ordinal));
        Assert.Equal(2, warnings.Count());
        Assert.DoesNotContain(
            logs.Messages,
            message => message.Contains(Hash[..5], StringComparison.OrdinalIgnoreCase));
    }

    private static async Task<bool> IsRefusedAsync(ServiceProvider services, string password)
    {
        await using var scope = services.CreateAsyncScope();
        var validator = scope.ServiceProvider.GetServices<IPasswordValidator<IdentityModuleUser>>()
            .OfType<BreachedPasswordValidator>().Single();
        var result = await validator.ValidateAsync(null!, new IdentityModuleUser("ada"), password);
        Assert.All(result.Errors, error => Assert.Equal("PasswordBreached", error.Code));
        return !result.Succeeded;
    }

    private static IServiceCollection Build(Action<IdentityModuleBuilder> configure)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Services.AddAuthentication();
        builder.AddIdentityModule(identity => configure(identity.UseSqlServer("Server=none")));
        return builder.Services;
    }

    private static ServiceProvider Online(string address, Logs logs)
    {
        var services = Build(identity => identity.RefuseBreachedPasswords(b => b.UseHaveIBeenPwned()));
        services.AddHttpClient(HaveIBeenPwned.HttpClientName)
            .ConfigureHttpClient(client => client.BaseAddress = new Uri(address));
        services.AddLogging(logging => logging.AddProvider(logs).SetMinimumLevel(LogLevel.Trace));
        return services.BuildServiceProvider();
    }

    private static ActivityListener Listen(ConcurrentQueue<string> activities)
    {
        var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "System.Net.Http",
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => activities.Enqueue(
                string.Join(' ', activity.TagObjects.Select(tag => tag.Value))),
        };
        ActivitySource.AddActivityListener(listener);
        return listener;
    }

    private sealed record Request(
        string Method,
        string Target,
        long Length,
        IReadOnlyList<string> Headers
    );

    private sealed class FakeService(
        WebApplication app
    ) : IAsyncDisposable
    {
        public ConcurrentQueue<Request> Requests { get; } = [];

        public string Address => app.Urls.Single() + "/";

        public static async Task<FakeService> StartAsync(string body, int status = StatusCodes.Status200OK)
        {
            var builder = WebApplication.CreateSlimBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            var app = builder.Build();
            var service = new FakeService(app);
            app.Run(async context =>
            {
                var request = context.Request;
                service.Requests.Enqueue(new Request(
                    request.Method,
                    request.Path + request.QueryString,
                    request.ContentLength ?? 0,
                    [.. request.Headers.Keys]));
                context.Response.StatusCode = status;
                await context.Response.WriteAsync(body, Cancel);
            });
            await app.StartAsync(Cancel);
            return service;
        }

        public ValueTask DisposeAsync() => app.DisposeAsync();
    }
}
