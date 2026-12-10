using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modularity;

/// <summary>
/// A business module: installs its own services. The host adds it explicitly with
/// <see cref="ModuleHostApplicationBuilderExtensions.AddModule{TModule}"/>; nothing is scanned.
/// </summary>
public interface IModule
{
    /// <summary>
    /// The stable module name in camelCase (<c>banking</c>): the one source for its schema, messaging and job names.
    /// Unique per host; see <see cref="ModuleName"/>.
    /// </summary>
    string Name { get; }

    /// <summary>Registers the module's services.</summary>
    /// <param name="services">The host's services.</param>
    /// <param name="configuration">The host's configuration.</param>
    void Install(IServiceCollection services, IConfiguration configuration);
}
