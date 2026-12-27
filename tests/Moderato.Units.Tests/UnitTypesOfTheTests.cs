using Moderato.Units.Primitives;

namespace Moderato.Units.Tests;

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

public sealed class Phase(
    UnitId id,
    UnitId parentId,
    UnitSlug slug,
    string name
) : Unit<Project>(id, parentId, slug, name);

public sealed class Location(
    UnitId id,
    UnitSlug slug,
    string name
) : Unit(id, slug, name);

public sealed class Hen(
    UnitId id,
    UnitId parentId,
    UnitSlug slug,
    string name
) : Unit<Egg>(id, parentId, slug, name);

public sealed class Egg(
    UnitId id,
    UnitId parentId,
    UnitSlug slug,
    string name
) : Unit<Hen>(id, parentId, slug, name);
