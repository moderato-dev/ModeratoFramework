using Moderato.Testing.Integration;

// One SQL Server per test run (MODERATO_TEST_SQL or a Testcontainers container); every test class gets its own
// database.
[assembly: AssemblyFixture(typeof(TestSqlServer))]
