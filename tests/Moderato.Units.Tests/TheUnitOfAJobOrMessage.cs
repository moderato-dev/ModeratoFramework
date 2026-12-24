using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Units.Tests;

public sealed class TheUnitOfAJobOrMessage
{
    private static readonly UnitId Core = UnitId.From(Guid.CreateVersion7());
    private static readonly UnitId Labs = UnitId.From(Guid.CreateVersion7());
    private static readonly UnitId Studio = UnitId.From(Guid.CreateVersion7());

    private static ServiceProvider Services(params UnitNode[] units) => new ServiceCollection()
        .AddModeratoUnits()
        .AddSingleton<IUnitTree>(new FixedTree(new UnitTree(units)))
        .BuildServiceProvider();

    private static IReadOnlyDictionary<string, string> CaptureIn(UnitPath path)
    {
        using var services = Services();
        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<UnitContextAccessor>().Set(path);
        return scope.ServiceProvider.GetRequiredService<IContextPropagator>().Capture();
    }

    private static UnitPath? RestoreIn(ServiceProvider services, IReadOnlyDictionary<string, string> headers)
    {
        using var scope = services.CreateScope();
        using var restored = scope.ServiceProvider.GetRequiredService<IContextPropagator>()
            .Restore(headers, scope.ServiceProvider);
        return scope.ServiceProvider.GetRequiredService<IUnitContext>().Path;
    }

    [Fact]
    public void Carries_only_the_id_of_its_own_unit() =>
        Assert.Equal(
            Studio.ToString(),
            Assert.Single(
                CaptureIn(UnitPath.Of<Workspace>(Core).Then<Project>(Studio)),
                header => header.Value.Contains(Studio.ToString(), StringComparison.Ordinal)
                    || header.Value.Contains(Core.ToString(), StringComparison.Ordinal)).Value);

    [Fact]
    public void A_unit_that_moved_since_works_below_its_new_parent()
    {
        var headers = CaptureIn(UnitPath.Of<Workspace>(Core).Then<Project>(Studio));
        using var services = Services(
            new UnitNode(typeof(Workspace), Labs, ParentId: null),
            new UnitNode(typeof(Project), Studio, Labs));

        var path = RestoreIn(services, headers);

        Assert.Equal((Labs, Studio), (path?.Find<Workspace>(), path?.Find<Project>()));
    }

    [Fact]
    public void A_unit_that_does_not_exist_any_more_is_an_error()
    {
        using var services = Services();

        var error = Assert.Throws<InvalidOperationException>(
            () => RestoreIn(services, CaptureIn(UnitPath.Of<Workspace>(Core))));

        Assert.Contains(Core.ToString(), error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_next_message_keeps_the_unit()
    {
        using var services = Services();
        using var scope = services.CreateScope();
        var propagator = scope.ServiceProvider.GetRequiredService<IContextPropagator>();
        using var restored = propagator.Restore(CaptureIn(UnitPath.Of<Workspace>(Core)), scope.ServiceProvider);

        Assert.Equal(Core.ToString(), propagator.Capture()[ContextHeaders.UnitId]);
    }

    private sealed class FixedTree(
        UnitTree tree
    ) : IUnitTree
    {
        public ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken) => ValueTask.FromResult(tree);

        public UnitTree GetNow() => tree;

        public void Evict()
        {
        }
    }
}
