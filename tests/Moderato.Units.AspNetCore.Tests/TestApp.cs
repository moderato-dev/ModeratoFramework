using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Context;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Testing.Integration;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Units.AspNetCore.Tests;

public sealed class Workspace(
    UnitId id,
    UnitSlug slug,
    string name
) : Unit(id, slug, name);

public sealed class Project(
    UnitId id,
    UnitId parentId,
    UnitSlug slug,
    string name
) : Unit<Workspace>(id, parentId, slug, name);

/// <summary>A minimal API in the documented order. <c>core</c> (once <c>old-core</c>) has the projects <c>studio</c>
/// and the archived <c>website</c>; <c>labs</c> has none.</summary>
internal sealed class TestApp : IAsyncDisposable
{
    public const string Read = "board.items.read";

    public const string LimitedToUnitsHeader = "x-test-credential-units";

    public const string Format = "/w/{workspace}/p/{project}";

    public static readonly UnitId Core = Id(1);
    public static readonly UnitId Labs = Id(2);
    public static readonly UnitId Studio = Id(3);
    public static readonly UnitId Website = Id(4);

    private readonly WebApplication _app;

    private TestApp(WebApplication app) => _app = app;

    public IServiceProvider Services => _app.Services;

    public static async Task<TestApp> StartAsync(
        Action<UnitResolutionBuilder>? units = null,
        Action<IServiceCollection>? services = null)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.AddAuthorization();
        builder.Services.AddModeratoCurrentUser();
        builder.Services.AddPermissions(Read);
        builder.Services.AddSingleton<IUnitTree>(new Board());
        builder.AddModeratoUnits(units ?? (chosen => chosen.UsePath<Project>(Format).ListWith<Workspace>(Read)
            .ListWith<Project>(Read)));
        services?.Invoke(builder.Services);

        var app = builder.Build();
        app.UseModeratoProblemDetails();
        app.UseModeratoUnitAddress();
        app.UseAuthentication();
        app.UseModeratoCurrentUser();
        // Stands in for an authentication handler of a credential limited to units (a personal key).
        app.Use((context, next) =>
        {
            if (context.Request.Headers.TryGetValue(LimitedToUnitsHeader, out var names))
            {
                context.Features.Set(new CredentialUnitsFeature(
                    [.. names.ToString().Split(',').Select(name => name switch
                    {
                        "core" => Core,
                        "labs" => Labs,
                        _ => Studio,
                    })]));
            }

            return next(context);
        });
        app.UseModeratoUnitResolution();
        app.UseAuthorization();
        app.MapGet("/where", (HttpContext context, IUnitContext unit) =>
            $"{context.Request.PathBase} {context.Request.Path} {Name(unit.Path)}");
        app.MapGet("/origin", (ICurrentOrigin origin) => origin.Origin.UnitId);
        app.MapPost("/where", () => "posted");
        app.MapGet("/items", () => "items").RequireAuthorization(Read);
        app.MapGet("/tasks", () => "tasks").RequireUnit<Project>();
        app.MapPost("/save", string (IUnitContext unit) =>
            throw new UnitArchivedException(unit.Path!.Units[^1].Value));
        app.MapModeratoUnitBreadcrumb();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return new TestApp(app);
    }

    public static Uri At(string address) => new(address, UriKind.Relative);

    public HttpClient CreateClient(string? userId = "user-1", string permission = Read)
    {
        var client = _app.GetTestServer().CreateClient();
        if (userId is null)
            return client;

        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.UserId, userId);
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.Permissions, permission);
        return client;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private static UnitId Id(int number) => UnitId.From(Guid.Parse($"0193a000-0000-7000-8000-{number:D12}"));

    private static string Name(UnitPath? path) =>
        path?.Units[^1].Value switch
        {
            null => "none",
            { } id when id == Core => "core",
            { } id when id == Studio => "studio",
            _ => "other",
        };

    private sealed class Board : IUnitTree
    {
        private static readonly UnitTree Tree = new(
        [
            new UnitNode(typeof(Workspace), Core, null)
            {
                Slug = UnitSlug.From("core"),
                Name = "Core",
                FormerSlugs = [new FormerUnitSlug(UnitSlug.From("old-core"), FreeFrom: null)],
            },
            new UnitNode(typeof(Workspace), Labs, null) { Slug = UnitSlug.From("labs"), Name = "Labs" },
            new UnitNode(typeof(Project), Studio, Core) { Slug = UnitSlug.From("studio"), Name = "Stúdio" },
            new UnitNode(typeof(Project), Website, Core)
            {
                Slug = UnitSlug.From("website"),
                Name = "Website",
                IsArchived = true,
            },
        ]);

        public ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken) => ValueTask.FromResult(Tree);

        public UnitTree GetNow() => Tree;

        public void Evict()
        {
        }
    }
}
