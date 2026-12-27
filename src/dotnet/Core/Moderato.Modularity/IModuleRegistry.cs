namespace Moderato.Modularity;

/// <summary>
/// The modules installed in the host, for edge packages that act per module (endpoints, AsyncAPI, migrations).
/// </summary>
public interface IModuleRegistry
{
    /// <summary>The installed modules, in the order the host added them.</summary>
    IReadOnlyList<IModule> Modules { get; }
}
