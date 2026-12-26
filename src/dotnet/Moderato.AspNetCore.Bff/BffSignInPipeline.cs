using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.Bff;

internal sealed class BffSignInPipeline : ISignInPipeline
{
    public void UseAfterAuthentication(IApplicationBuilder app)
    {
        app.UseModeratoBff();
    }

    public void UseAfterAuthorization(IApplicationBuilder app) =>
        app.Use(next => context => SignInRequirementMiddleware.CheckAsync(context, next));

    public IEndpointRouteBuilder MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapModeratoBff();
        return app.MapGroup("").RequireBffCsrfHeader();
    }
}
