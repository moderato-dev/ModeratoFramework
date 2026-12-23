namespace Moderato.Context;

internal sealed class NoRestore : IDisposable
{
    public static readonly NoRestore Instance = new();

    private NoRestore()
    {
    }

    public void Dispose()
    {
    }
}
