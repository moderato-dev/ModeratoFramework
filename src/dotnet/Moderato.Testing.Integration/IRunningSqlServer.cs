namespace Moderato.Testing.Integration;

/// <summary>A SQL Server container of this test run; disposing it removes the container.</summary>
internal interface IRunningSqlServer : IAsyncDisposable
{
    /// <summary>The server-level connection string.</summary>
    string ConnectionString { get; }
}
