using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moderato.Context;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Idempotency.Tests;

/// <summary>
/// A tiny minimal API on a <see cref="TestServer"/> with the middleware order of a Moderato host: authentication, user
/// and tenant of the request, authorization, idempotency, endpoints. Fake time; test sign-in by header.
/// </summary>
internal sealed class TestApp : IAsyncDisposable
{
    private readonly WebApplication _app;

    private TestApp(WebApplication app, FakeTimeProvider time)
    {
        _app = app;
        Time = time;
    }

    public FakeTimeProvider Time { get; }

    /// <summary>
    /// The app's clock starts here; stores created by a test use a clock from <see cref="NewClock"/> so stored keys
    /// expire on the same timeline.
    /// </summary>
    public static readonly DateTimeOffset Start = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// A clock at <see cref="Start"/>, for stores the test creates itself (never the real clock: keys would expire as
    /// the calendar moves on).
    /// </summary>
    public static FakeTimeProvider NewClock() => new(Start);

    public IServiceProvider Services => _app.Services;

    public IEnumerable<Endpoint> Endpoints =>
        ((IEndpointRouteBuilder)_app).DataSources.SelectMany(source => source.Endpoints);

    public static async Task<TestApp> StartAsync(
        Action<WebApplication> map,
        Action<IServiceCollection>? services = null,
        bool isIdempotencyUsed = true,
        Action<IHostApplicationBuilder>? host = null,
        string environment = "Testing")
    {
        var time = NewClock();
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddProblemDetails();
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.AddAuthorization();
        builder.Services.AddModeratoMultiTenancy();
        builder.Services.AddModeratoIdempotency().AddInMemoryIdempotencyStore();
        services?.Invoke(builder.Services);
        host?.Invoke(builder);

        var app = builder.Build();
        app.UseAuthentication();
        app.Use(SetUserAndTenant);
        app.UseAuthorization();
        if (isIdempotencyUsed)
            app.UseModeratoIdempotency();
        map(app);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return new TestApp(app, time);
    }

    public HttpClient CreateClient(string userId = "user-1", string? tenantId = TestTenants.Acme)
    {
        var client = _app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.UserId, userId);
        if (tenantId is not null)
            client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.TenantId, tenantId);
        return client;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    // Stand-in for the AspNetCore.MultiTenancy middleware: fills the request's user and tenant from the sign-in.
    private static Task SetUserAndTenant(HttpContext context, RequestDelegate next)
    {
        if (context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value is { } userId)
            context.RequestServices.GetRequiredService<CurrentUserAccessor>().Set(userId);
        if (context.User.FindFirst("tenant_id")?.Value is { } tenantId)
            context.RequestServices.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(tenantId, null));
        return next(context);
    }
}
