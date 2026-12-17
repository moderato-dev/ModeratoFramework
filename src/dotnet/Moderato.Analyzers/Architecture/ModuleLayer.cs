namespace Moderato.Analyzers.Architecture;

/// <summary>The project kinds of a module (architecture.md, "Projects per module").</summary>
internal enum ModuleLayer
{
    DomainShared,
    Domain,
    ApplicationContracts,
    Application,
    Infrastructure,
    Api,
    Module,
}
