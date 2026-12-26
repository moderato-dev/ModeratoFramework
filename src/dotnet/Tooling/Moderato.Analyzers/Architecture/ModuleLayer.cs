namespace Moderato.Analyzers.Architecture;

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
