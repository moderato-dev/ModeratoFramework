namespace Moderato.Testing.Integration.Tests.Fixtures;

/// <summary>
/// The tests that need SQL Server share one <see cref="TestSqlServer"/>. A collection fixture, not an assembly fixture as in
/// a module's integration tests: the fast tests of this project must run without SQL Server or Docker.
/// </summary>
[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}
