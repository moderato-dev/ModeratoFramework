using System.Reflection;

namespace Moderato.Testing.Architecture;

/// <summary>
/// The assemblies of one module, by layer (architecture.md, "Projects per module"). Configure only the layers a rule
/// needs; a rule whose layer is missing fails with <see cref="InvalidOperationException"/> instead of passing
/// vacuously. Assembly names must follow the project names: <c>Banking.Domain</c>,
/// <c>Banking.Application.Contracts</c>, ...
/// </summary>
public sealed class ModuleAssemblies
{
    private readonly List<string> _allowedDomainReferences = [];

    internal List<Assembly> DomainSharedAssemblies { get; } = [];

    internal List<Assembly> DomainAssemblies { get; } = [];

    internal List<Assembly> ApplicationContractsAssemblies { get; } = [];

    internal List<Assembly> ApplicationAssemblies { get; } = [];

    internal List<Assembly> InfrastructureAssemblies { get; } = [];

    internal List<Assembly> ApiAssemblies { get; } = [];

    internal List<Assembly> ModuleAssembliesList { get; } = [];

    internal List<Assembly> MigrationsAssemblies { get; } = [];

    internal IReadOnlyList<string> AllowedDomainReferences => _allowedDomainReferences;

    /// <summary>The <c>&lt;Module&gt;.Domain.Shared</c> assembly: constants, IDs, domain errors.</summary>
    /// <param name="assemblies">The assemblies.</param>
    /// <returns>This configuration.</returns>
    public ModuleAssemblies DomainShared(params Assembly[] assemblies) => Add(DomainSharedAssemblies, assemblies);

    /// <summary>The <c>&lt;Module&gt;.Domain</c> assembly: aggregates, value objects, ports.</summary>
    /// <param name="assemblies">The assemblies.</param>
    /// <returns>This configuration.</returns>
    public ModuleAssemblies Domain(params Assembly[] assemblies) => Add(DomainAssemblies, assemblies);

    /// <summary>
    /// The <c>&lt;Module&gt;.Application.Contracts</c> assembly: requests, responses, integration events.
    /// </summary>
    /// <param name="assemblies">The assemblies.</param>
    /// <returns>This configuration.</returns>
    public ModuleAssemblies ApplicationContracts(params Assembly[] assemblies) =>
        Add(ApplicationContractsAssemblies, assemblies);

    /// <summary>The <c>&lt;Module&gt;.Application</c> assembly: handlers.</summary>
    /// <param name="assemblies">The assemblies.</param>
    /// <returns>This configuration.</returns>
    public ModuleAssemblies Application(params Assembly[] assemblies) => Add(ApplicationAssemblies, assemblies);

    /// <summary>
    /// The <c>&lt;Module&gt;.Infrastructure.&lt;Integration&gt;</c> assemblies: repositories, adapters.
    /// </summary>
    /// <param name="assemblies">The assemblies.</param>
    /// <returns>This configuration.</returns>
    public ModuleAssemblies Infrastructure(params Assembly[] assemblies) => Add(InfrastructureAssemblies, assemblies);

    /// <summary>The <c>&lt;Module&gt;.Api</c> assembly: endpoints.</summary>
    /// <param name="assemblies">The assemblies.</param>
    /// <returns>This configuration.</returns>
    public ModuleAssemblies Api(params Assembly[] assemblies) => Add(ApiAssemblies, assemblies);

    /// <summary>The <c>&lt;Module&gt;.Module</c> assembly: the <c>IModule</c> implementation.</summary>
    /// <param name="assemblies">The assemblies.</param>
    /// <returns>This configuration.</returns>
    public ModuleAssemblies Module(params Assembly[] assemblies) => Add(ModuleAssembliesList, assemblies);

    /// <summary>
    /// The <c>&lt;Module&gt;.Database.Migrations</c> assembly: the module's migrations and its <c>[assembly:
    /// ModuleMigrationsAssembly]</c> marker (ADR-0005).
    /// </summary>
    /// <param name="assemblies">The assemblies.</param>
    /// <returns>This configuration.</returns>
    public ModuleAssemblies Migrations(params Assembly[] assemblies) => Add(MigrationsAssemblies, assemblies);

    /// <summary>
    /// Allows Domain and Domain.Shared to reference more BCL-only packages (ADR-0012). Same notation as the analyzer
    /// option <c>moderato.domain_allowed_references</c>: an assembly name, or a prefix with a trailing <c>*</c>.
    /// </summary>
    /// <param name="names">Assembly names or prefixes.</param>
    /// <returns>This configuration.</returns>
    public ModuleAssemblies AllowDomainReferences(params string[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        _allowedDomainReferences.AddRange(names);
        return this;
    }

    internal IEnumerable<Assembly> All =>
        DomainSharedAssemblies.Concat(DomainAssemblies).Concat(ApplicationContractsAssemblies).Concat(
            ApplicationAssemblies)
            .Concat(InfrastructureAssemblies).Concat(ApiAssemblies).Concat(ModuleAssembliesList);

    private ModuleAssemblies Add(List<Assembly> target, Assembly[] assemblies)
    {
        ArgumentNullException.ThrowIfNull(assemblies);
        target.AddRange(assemblies);
        return this;
    }
}
