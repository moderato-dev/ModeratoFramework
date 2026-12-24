namespace Moderato.Testing.Integration;

internal interface IRunningSqlServer : IAsyncDisposable
{
    string ConnectionString { get; }
}
