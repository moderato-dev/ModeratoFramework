namespace Moderato.Context;

/// <summary>The undo of a restore that changed nothing, or only state that ends with its DI scope.</summary>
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
