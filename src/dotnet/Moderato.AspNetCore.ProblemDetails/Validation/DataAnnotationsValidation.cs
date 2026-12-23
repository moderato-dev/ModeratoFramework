using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Validation;

namespace Moderato.AspNetCore.ProblemDetails.Validation;

// ASP.NET Core's generator only sees the compilation that calls AddValidation; module contracts live in other
// assemblies.
internal sealed class DataAnnotationsValidation(
    IServiceProviderIsService? services
) : IConfigureOptions<ValidationOptions>
{
    public void Configure(ValidationOptions options) => options.Resolvers.Add(new DataAnnotationsResolver(services));
}
