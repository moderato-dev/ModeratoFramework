namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// Endpoint metadata added by <see cref="EndpointRouteBuilderExtensions.MapModules"/>: the module that mapped the
/// endpoint.
/// </summary>
/// <param name="ModuleName">The module name (<c>IModule.Name</c>), e.g. <c>banking</c>.</param>
public sealed record ModuleEndpointMetadata(string ModuleName);
