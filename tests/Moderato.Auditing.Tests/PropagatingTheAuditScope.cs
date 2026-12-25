using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;
using Moderato.Context;

namespace Moderato.Auditing.Tests;

public sealed class PropagatingTheAuditScope : IDisposable
{
    private const string ScopeId = "0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47";

    private readonly ServiceProvider _provider = new ServiceCollection().AddModeratoAuditing().BuildServiceProvider(
        validateScopes: true);

    public void Dispose() => _provider.Dispose();

    private IAuditContext Context => _provider.GetRequiredService<IAuditContext>();

    private IReadOnlyDictionary<string, string> Capture()
    {
        using var scope = _provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();
    }

    private static IDisposable Restore(IServiceScope scope, Dictionary<string, string> headers) =>
        scope.ServiceProvider.GetRequiredService<IContextPropagator>().Restore(headers, scope.ServiceProvider);

    [Fact]
    public void Captures_the_id_and_key_of_the_current_scope()
    {
        using var audit = _provider.GetRequiredService<IAuditScopeFactory>().Begin("audit.accounts.opened");

        var headers = Capture();

        Assert.Equal(audit.Id.ToString(), headers[ContextHeaders.AuditScopeId]);
        Assert.Equal("audit.accounts.opened", headers[ContextHeaders.AuditScopeKey]);
    }

    [Fact]
    public void Captures_nothing_outside_a_scope()
    {
        var headers = Capture();

        Assert.False(headers.ContainsKey(ContextHeaders.AuditScopeId));
        Assert.False(headers.ContainsKey(ContextHeaders.AuditScopeKey));
    }

    [Fact]
    public void Restores_a_child_of_the_captured_scope_until_disposed()
    {
        using var scope = _provider.CreateScope();

        var restored = Restore(
            scope,
            new()
            {
                [ContextHeaders.AuditScopeId] = ScopeId,
                [ContextHeaders.AuditScopeKey] = "audit.accounts.opened"
            });
        var child = Context.Current;
        restored.Dispose();

        Assert.NotNull(child);
        Assert.Equal(AuditScopeId.Parse(ScopeId, null), child.ParentId);
        Assert.NotEqual(AuditScopeId.Parse(ScopeId, null), child.Id);
        Assert.Equal("audit.accounts.opened", child.Key);
        Assert.Null(Context.Current);
    }

    [Fact]
    public void Restores_the_extensions_of_the_captured_scope()
    {
        IReadOnlyDictionary<string, string> headers;
        using (var audit = _provider.GetRequiredService<IAuditScopeFactory>().Begin("audit.texts.suggested"))
        {
            audit.Extend("aiModel", "claude");
            audit.Extend("tokens", 1200);
            headers = Capture();
        }

        using var scope = _provider.CreateScope();
        using var restored = Restore(scope, new(headers));

        Assert.Equal(
            new Dictionary<string, AuditValue> { ["aiModel"] = "claude", ["tokens"] = 1200 },
            Context.Current!.Extensions);
    }

    [Fact]
    public void Restores_the_parameters_of_the_captured_scope()
    {
        var parameters = new Dictionary<string, AuditValue> { ["reason"] = "Zaal te klein (café)", ["seats"] = 2 };
        IReadOnlyDictionary<string, string> headers;
        using (_provider.GetRequiredService<IAuditScopeFactory>().Begin("audit.payments.refund-requested", parameters))
            headers = Capture();

        using var scope = _provider.CreateScope();
        using var restored = Restore(scope, new(headers));

        Assert.Equal(parameters, Context.Current!.Parameters);
    }

    [Theory]
    [InlineData(ContextHeaders.AuditScopeParameters)]
    [InlineData(ContextHeaders.AuditScopeExtensions)]
    public void Refuses_unreadable_values(string header)
    {
        using var scope = _provider.CreateScope();

        Assert.Throws<FormatException>(() => Restore(
            scope,
            new()
            {
                [ContextHeaders.AuditScopeId] = ScopeId,
                [ContextHeaders.AuditScopeKey] = "audit.accounts.opened",
                [header] = "{",
            }));
    }

    [Fact]
    public void Restores_no_scope_without_a_scope_header()
    {
        using var scope = _provider.CreateScope();

        using var restored = Restore(scope, []);

        Assert.Null(Context.Current);
    }

    [Theory]
    [InlineData("not-a-guid", "audit.accounts.opened")]
    [InlineData(ScopeId, "accounts.opened")]
    public void Refuses_an_invalid_scope_header(string id, string key)
    {
        using var scope = _provider.CreateScope();

        Assert.ThrowsAny<FormatException>(
            () => Restore(scope, new() { [ContextHeaders.AuditScopeId] = id, [ContextHeaders.AuditScopeKey] = key }));
    }

    [Fact]
    public void Refuses_a_scope_id_without_a_key()
    {
        using var scope = _provider.CreateScope();

        Assert.Throws<FormatException>(() => Restore(scope, new() { [ContextHeaders.AuditScopeId] = ScopeId }));
    }

    [Fact]
    public void Carries_the_scope_after_the_trace_context_culture_user_and_origin()
    {
        var carriers = new ServiceCollection().AddModeratoAuditing().Where(
            d => d.ServiceType == typeof(IContextCarrier)).ToList();

        Assert.Equal(5, carriers.Count);
        Assert.Equal("AuditScopeContextCarrier", carriers[^1].ImplementationFactory?.Method.ReturnType.Name);
    }
}
