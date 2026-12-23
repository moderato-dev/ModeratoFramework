namespace Moderato.Testing.Integration;

internal interface ISqlServerContainers
{
    bool IsDockerAvailable();

    Task<IRunningSqlServer> StartAsync(CancellationToken cancellationToken);
}
