using Moderato.Units.Primitives;

namespace Moderato.Units.Tests;

public sealed class Workspace : Unit;

public sealed class Project : Unit<Workspace>;

public sealed class Phase : Unit<Project>;

public sealed class Location : Unit;

public sealed class Hen : Unit<Egg>;

public sealed class Egg : Unit<Hen>;
