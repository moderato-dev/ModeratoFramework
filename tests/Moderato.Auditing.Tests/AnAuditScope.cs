using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;

namespace Moderato.Auditing.Tests;

public sealed class AnAuditScope : IDisposable
{
    private sealed class FixedTime(
        DateTimeOffset now
    ) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 30, 0, TimeSpan.Zero);

    private readonly ServiceProvider _provider = new ServiceCollection()
        .AddSingleton<TimeProvider>(new FixedTime(Now))
        .AddModeratoAuditing()
        .BuildServiceProvider(validateScopes: true);

    public void Dispose() => _provider.Dispose();

    private IAuditScopeFactory Scopes => _provider.GetRequiredService<IAuditScopeFactory>();

    private IAuditContext Context => _provider.GetRequiredService<IAuditContext>();

    [Fact]
    public void Is_current_until_it_is_disposed()
    {
        var scope = Scopes.Begin("audit.accounts.opened");
        var during = Context.Current;

        scope.Dispose();

        Assert.Same(scope, during);
        Assert.Null(Context.Current);
    }

    [Fact]
    public void Carries_its_key_and_typed_parameters()
    {
        using var scope = Scopes.Begin(
            "audit.accounts.opened",
            new Dictionary<string, AuditValue> { ["accountName"] = "Holiday savings" });

        Assert.Equal("audit.accounts.opened", scope.Key);
        Assert.Equal((AuditValue)"Holiday savings", scope.Parameters["accountName"]);
    }

    [Fact]
    public void Takes_its_values_as_names_with_typed_values()
    {
        using var parent = Scopes.Begin("audit.organisations.signed-up");
        using var scope = Scopes.Begin("audit.halls.created", ("hallName", "Main hall"), ("zones", 3));

        Assert.Equal((AuditValue)"Main hall", scope.Parameters["hallName"]);
        Assert.Equal((AuditValue)3L, scope.Parameters["zones"]);
        Assert.Equal((AuditCategory.Change, parent.Id), (scope.Category, scope.ParentId));
    }

    [Fact]
    public void Rejects_a_name_that_is_there_twice() =>
        Assert.Throws<ArgumentException>(() => Scopes.Begin("audit.halls.created", ("zones", 1), ("zones", 2)));

    [Fact]
    public void Keeps_its_parameters_when_the_caller_changes_the_dictionary_afterwards()
    {
        var parameters = new Dictionary<string, AuditValue> { ["accountName"] = "Holiday savings" };
        using var scope = Scopes.Begin("audit.accounts.opened", parameters);

        parameters["accountName"] = "Other";

        Assert.Equal((AuditValue)"Holiday savings", scope.Parameters["accountName"]);
    }

    [Fact]
    public void Has_no_parameters_when_none_are_given()
    {
        using var scope = Scopes.Begin("audit.accounts.opened");

        Assert.Empty(scope.Parameters);
    }

    [Fact]
    public void Gets_a_time_ordered_id_from_the_time_provider()
    {
        using var scope = Scopes.Begin("audit.accounts.opened");

        Assert.Equal(7, scope.Id.Value.Version);
        Assert.Equal(Guid.CreateVersion7(Now).ToString()[..13], scope.Id.ToString()[..13]);
    }

    [Fact]
    public void Records_the_trace_it_began_in()
    {
        using var activity = new Activity("open account");
        activity.SetIdFormat(ActivityIdFormat.W3C).Start();

        using var scope = Scopes.Begin("audit.accounts.opened");

        Assert.Equal(activity.TraceId.ToHexString(), scope.TraceId);
    }

    [Fact]
    public void Has_no_trace_outside_a_trace()
    {
        Activity.Current = null;

        using var scope = Scopes.Begin("audit.accounts.opened");

        Assert.Null(scope.TraceId);
    }

    [Fact]
    public void Has_no_parent_when_it_begins_outside_a_scope()
    {
        using var scope = Scopes.Begin("audit.accounts.opened");

        Assert.Null(scope.ParentId);
    }

    [Fact]
    public void Becomes_a_child_of_the_scope_it_begins_in()
    {
        using var parent = Scopes.Begin("audit.accounts.opened");

        using var child = Scopes.Begin("audit.customers.checked");

        Assert.Equal(parent.Id, child.ParentId);
        Assert.Same(child, Context.Current);
    }

    [Fact]
    public void Makes_its_parent_current_again_when_disposed()
    {
        using var parent = Scopes.Begin("audit.accounts.opened");
        var child = Scopes.Begin("audit.customers.checked");

        child.Dispose();

        Assert.Same(parent, Context.Current);
    }

    [Fact]
    public void Ends_once_when_disposed_twice()
    {
        using var parent = Scopes.Begin("audit.accounts.opened");
        var child = Scopes.Begin("audit.customers.checked");

        child.Dispose();
        child.Dispose();

        Assert.Same(parent, Context.Current);
    }

    [Fact]
    public async Task Flows_into_awaited_calls()
    {
        using var scope = Scopes.Begin("audit.accounts.opened");

        var seen = await Task.Run(() => Context.Current, TestContext.Current.CancellationToken);

        Assert.Same(scope, seen);
    }

    [Fact]
    public async Task Is_not_visible_to_a_flow_that_started_before_it()
    {
        using var started = new SemaphoreSlim(0);
        using var begun = new SemaphoreSlim(0);
        var other = Task.Run(async () =>
        {
            started.Release();
            await begun.WaitAsync(TestContext.Current.CancellationToken);
            return Context.Current;
        }, TestContext.Current.CancellationToken);
        await started.WaitAsync(TestContext.Current.CancellationToken);

        using var scope = Scopes.Begin("audit.accounts.opened");
        begun.Release();

        Assert.Null(await other);
    }

    [Theory]
    [InlineData("")]
    [InlineData("accounts.opened")]
    [InlineData("audit.")]
    [InlineData("Audit.accounts.opened")]
    public void Rejects_a_key_that_is_not_an_audit_key(string key) =>
        Assert.Throws<ArgumentException>(() => Scopes.Begin(key));

    [Fact]
    public void Rejects_an_empty_parameter_name() =>
        Assert.Throws<ArgumentException>(
            () => Scopes.Begin("audit.accounts.opened", new Dictionary<string, AuditValue> { [" "] = 1 }));

    [Fact]
    public void Takes_app_specific_data_and_keeps_the_last_value()
    {
        using var scope = Scopes.Begin("audit.texts.suggested");

        scope.Extend("aiModel", "small");
        Scopes.Current!.Extend("aiModel", "large");

        Assert.Equal(new Dictionary<string, AuditValue> { ["aiModel"] = "large" }, scope.Extensions);
    }

    [Fact]
    public void Hands_its_app_specific_data_to_the_scopes_begun_in_it_and_gets_none_back()
    {
        using var parent = Scopes.Begin("audit.texts.suggested");
        parent.Extend("aiModel", "large");

        using var child = Scopes.Begin("audit.texts.saved");
        child.Extend("tokens", 1200);

        Assert.Equal(new Dictionary<string, AuditValue> { ["aiModel"] = "large", ["tokens"] = 1200 }, child.Extensions);
        Assert.Equal(new Dictionary<string, AuditValue> { ["aiModel"] = "large" }, parent.Extensions);
    }

    [Fact]
    public void Is_shared_by_the_context_and_the_factory() =>
        Assert.Same(_provider.GetRequiredService<IAuditContext>(), _provider.GetRequiredService<IAuditScopeFactory>());
}
