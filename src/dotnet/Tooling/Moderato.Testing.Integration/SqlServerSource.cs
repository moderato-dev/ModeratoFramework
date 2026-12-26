namespace Moderato.Testing.Integration;

/// <summary>Where the SQL Server of a test run came from (ADR-0017).</summary>
public enum SqlServerSource
{
    /// <summary>Not resolved yet.</summary>
    None,

    /// <summary>
    /// The server-level connection string in <c>MODERATO_TEST_SQL</c> (in-image SQL Server, sidecar, host).
    /// </summary>
    EnvironmentVariable,

    /// <summary>A container started through Testcontainers, because a Docker daemon answered.</summary>
    Testcontainers,
}
