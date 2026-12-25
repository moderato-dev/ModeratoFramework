using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;

namespace Moderato.AspNetCore.Auditing.Tests;

/// <summary>
/// A tiny minimal API on a <see cref="TestServer"/> with Moderato.Auditing; scopes are recorded as they begin and end.
/// </summary>
internal sealed class TestApp : IAsyncDisposable
{
    private readonly WebApplication _app;

    private TestApp(WebApplication app)
    {
        _app = app;
        Scopes = app.Services.GetRequiredService<RecordingScopes>();
        Client = app.GetTestClient();
    }

    public HttpClient Client { get; }

    public IAuditPolicy Policy => _app.Services.GetRequiredService<IAuditPolicy>();

    public RecordingScopes Scopes { get; }

    public IEnumerable<Endpoint> Endpoints =>
        ((IEndpointRouteBuilder)_app).DataSources.SelectMany(source => source.Endpoints);

    public static async Task<TestApp> StartAsync(
        Action<WebApplication> map,
        Action<IServiceCollection>? services = null)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddModeratoAuditing();
        builder.Services.AddSingleton(
            provider => new RecordingScopes((IAuditScopeFactory)provider.GetRequiredService<IAuditContext>()));
        builder.Services.AddSingleton<IAuditScopeFactory>(provider => provider.GetRequiredService<RecordingScopes>());
        services?.Invoke(builder.Services);
        var app = builder.Build();
        map(app);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return new TestApp(app);
    }

    public async ValueTask DisposeAsync()
    {
        Client.Dispose();
        await _app.DisposeAsync();
    }
}

/// <summary>
/// A hand-written spy around the real factory: which scopes began, with what, and whether they ended.
/// </summary>
internal sealed class RecordingScopes(
    IAuditScopeFactory inner
) : IAuditScopeFactory
{
    private readonly List<Recorded> _begun = [];
    private readonly Lock _lock = new();

    public IReadOnlyList<Recorded> Begun
    {
        get
        {
            lock (_lock)
                return [.. _begun];
        }
    }

    public IAuditScope? Current => inner.Current;

    public IAuditScope Begin(
        string key,
        IReadOnlyDictionary<string, AuditValue>? parameters = null,
        AuditCategory category = AuditCategory.Change)
    {
        var recorded = new Recorded(inner.Begin(key, parameters, category));
        lock (_lock)
            _begun.Add(recorded);
        return recorded;
    }

    internal sealed class Recorded(
        IAuditScope scope
    ) : IAuditScope
    {
        public bool IsEnded { get; private set; }

        public AuditScopeId Id => scope.Id;

        public AuditScopeId? ParentId => scope.ParentId;

        public string Key => scope.Key;

        public AuditCategory Category => scope.Category;

        public IReadOnlyDictionary<string, AuditValue> Parameters => scope.Parameters;

        public string? TraceId => scope.TraceId;

        public IReadOnlyDictionary<string, AuditValue> Extensions => scope.Extensions;

        public void Extend(string name, AuditValue value) => scope.Extend(name, value);

        public void Dispose()
        {
            IsEnded = true;
            scope.Dispose();
        }
    }
}
