using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.Bff;

/// <summary>
/// The cookie BFF in the pipeline <c>UseModerato()</c> builds; registered by <c>AddModeratoBff()</c>.
/// </summary>
internal sealed class BffSignInPipeline : ISignInPipeline
{
    public void UseAfterAuthentication(IApplicationBuilder app)
    {
        app.UseModeratoBff();
    }

    public IEndpointRouteBuilder MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapModeratoBff();
        return app.MapGroup("").RequireBffCsrfHeader();
    }
}
