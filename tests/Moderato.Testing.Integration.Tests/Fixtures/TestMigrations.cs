namespace Moderato.Testing.Integration.Tests.Fixtures;

/// <summary>Stands in for a module's FluentMigrator migrations: any tool plugs in as a delegate.</summary>
internal static class TestMigrations
{
    public const string SeededGreeting = "Hello from the migration";

    public static Task RunAsync(string connectionString, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Sql.ExecuteAsync(connectionString, $"""
            CREATE TABLE dbo.Greetings (Text nvarchar(100) NOT NULL);
            INSERT dbo.Greetings (Text) VALUES (N'{SeededGreeting}');
            CREATE TABLE dbo.Countries (Code char(2) NOT NULL PRIMARY KEY);
            INSERT dbo.Countries (Code) VALUES ('BE');
            CREATE TABLE dbo.Customers (Id int NOT NULL PRIMARY KEY, CountryCode char(2) NOT NULL REFERENCES dbo.Countries (Code));
            CREATE TABLE dbo.Orders (Id int NOT NULL PRIMARY KEY, CustomerId int NOT NULL REFERENCES dbo.Customers (Id));
            """);
    }
}
