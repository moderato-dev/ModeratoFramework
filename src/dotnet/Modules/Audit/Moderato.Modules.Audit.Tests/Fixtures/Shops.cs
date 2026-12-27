using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Moderato.Modules.Audit.Tests.Fixtures;

internal sealed class Region(
    UnitId id,
    UnitSlug slug,
    string name
) : Unit(id, slug, name);

internal sealed class Shop(
    UnitId id,
    UnitId parentId,
    UnitSlug slug,
    string name
) : Unit<Region>(id, parentId, slug, name);

// The units, roles per unit and user names of an app; the claims of the caller play no part.
internal static class Shops
{
    public static readonly UnitId North = UnitId.From(new Guid("0193a6f2-7c41-7d2e-9b10-000000000001"));
    public static readonly UnitId NorthShop = UnitId.From(new Guid("0193a6f2-7c41-7d2e-9b10-000000000002"));
    public static readonly UnitId OtherNorthShop = UnitId.From(new Guid("0193a6f2-7c41-7d2e-9b10-000000000003"));
    public static readonly UnitId South = UnitId.From(new Guid("0193a6f2-7c41-7d2e-9b10-000000000004"));
    public static readonly UnitId SouthShop = UnitId.From(new Guid("0193a6f2-7c41-7d2e-9b10-000000000005"));

    public static readonly UnitTree Tree = new(
    [
        new UnitNode(typeof(Region), North, null) { Name = "North" },
        new UnitNode(typeof(Shop), NorthShop, North) { Name = "Shop 1" },
        new UnitNode(typeof(Shop), OtherNorthShop, North) { Name = "Shop 2" },
        new UnitNode(typeof(Region), South, null) { Name = "South" },
        new UnitNode(typeof(Shop), SouthShop, South) { Name = "Shop 1" },
    ]);

    // Without units for a permission: everywhere.
    public static Action<IServiceCollection> With(params (string Permission, UnitId[] Units)[] roles) => services =>
    {
        services.AddSingleton<IUnitTree>(new StoredTree());
        services.AddSingleton<IUnitAccess>(new Roles(roles.ToDictionary(role => role.Permission, role => role.Units)));
        services.AddSingleton<IUserNames>(new People());
    };

    private sealed class StoredTree : IUnitTree
    {
        public ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken) => ValueTask.FromResult(Tree);

        public UnitTree GetNow() => Tree;

        public void Evict()
        {
        }
    }

    private sealed class Roles(
        Dictionary<string, UnitId[]> units
    ) : IUnitAccess
    {
        public ValueTask<VisibleUnits> GetAsync(string permission, CancellationToken cancellationToken) =>
            ValueTask.FromResult(units.GetValueOrDefault(permission) switch
            {
                null => VisibleUnits.Of(Tree, []),
                [] => VisibleUnits.Everywhere(Tree),
                var held => VisibleUnits.Of(Tree, held),
            });
    }

    private sealed class People : IUserNames
    {
        private static readonly UserName[] Names = [new("user-42", "Jos Peeters"), new("user-7", "Mia Jansen")];

        public ValueTask<IReadOnlyDictionary<string, string>> FindAsync(
            IReadOnlyCollection<string> userIds,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyDictionary<string, string>>(
                Names.Where(user => userIds.Contains(user.UserId))
                    .ToDictionary(user => user.UserId, user => user.Name));

        public ValueTask<IReadOnlyList<UserName>> SearchAsync(
            string search,
            int maxCount,
            CancellationToken cancellationToken) =>
            ValueTask.FromResult<IReadOnlyList<UserName>>(
                [
                    .. Names.Where(user => user.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
                        .Take(maxCount),
                ]);
    }
}
