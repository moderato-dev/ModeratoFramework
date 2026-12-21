using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Validation;

namespace Moderato.AspNetCore.ProblemDetails.Validation;

/// <summary>
/// Adds <see cref="DataAnnotationsResolver"/> after the resolvers a host's own source generator inserts first.
/// ASP.NET Core's generator only sees endpoints and types of the compilation that calls <c>AddValidation</c>; module
/// endpoints and contracts live in other assemblies, so this resolver reads their attributes by reflection.
/// </summary>
internal sealed class DataAnnotationsValidation(
    IServiceProviderIsService? services
) : IConfigureOptions<ValidationOptions>
{
    public void Configure(ValidationOptions options) => options.Resolvers.Add(new DataAnnotationsResolver(services));
}
