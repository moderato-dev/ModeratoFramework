using System.Diagnostics.CodeAnalysis;

namespace Moderato.Modularity;

/// <summary>
/// Marks a reusable module the framework ships (<c>Moderato.Modules.*</c>, e.g. the audit module). Hosts give framework
/// modules their own space: the web host mounts them under <c>/api/moderato/{name}</c>, where app modules cannot go.
/// Never implement it in an app module.
/// </summary>
[SuppressMessage(
    "Design",
    "CA1040:Avoid empty interfaces",
    Justification = "A type-checked marker read by the hosts; an attribute would need reflection.")]
public interface IFrameworkModule : IModule;
