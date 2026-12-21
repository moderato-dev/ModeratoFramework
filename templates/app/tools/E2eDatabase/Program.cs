using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

// create|drop <name> on the server of MODERATO_TEST_SQL (a server-level connection string). Names: moderatoapp_e2e_ +
// letters, digits, _.
if (args is not [("create" or "drop") and var verb, var name] || !Regex.IsMatch(
    name,
    "^moderatoapp_e2e_[A-Za-z0-9_]{1,64}$",
    RegexOptions.None,
    TimeSpan.FromSeconds(1)))
{
    await Console.Error.WriteLineAsync(
        "Usage: E2eDatabase create|drop moderatoapp_e2e_<suffix>   (server: MODERATO_TEST_SQL)");
    return 2;
}

var server = Environment.GetEnvironmentVariable("MODERATO_TEST_SQL");
if (string.IsNullOrWhiteSpace(server))
{
    await Console.Error.WriteLineAsync(
        "Set MODERATO_TEST_SQL to a server-level connection string (devcontainer: eval \"$(bash "
        + "scripts/dev/start-sql.sh)\").");
    return 2;
}

var builder = new SqlConnectionStringBuilder(server) { InitialCatalog = "master" };
await using var connection = new SqlConnection(builder.ConnectionString);
await connection.OpenAsync();
await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // The name is checked against a strict pattern above and bracket-quoted.
command.CommandText = verb == "create"
    ? $"IF DB_ID(N'{name}') IS NULL CREATE DATABASE [{name}];"
    : $"IF DB_ID(N'{name}') IS NOT NULL BEGIN ALTER DATABASE [{name}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP "
        + $"DATABASE [{name}]; END";
#pragma warning restore CA2100
await command.ExecuteNonQueryAsync();
builder.InitialCatalog = name;
Console.WriteLine(verb == "create" ? builder.ConnectionString : $"Dropped {name}.");
return 0;
