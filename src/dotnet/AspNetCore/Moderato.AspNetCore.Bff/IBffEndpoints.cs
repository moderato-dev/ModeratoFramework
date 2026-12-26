using Microsoft.AspNetCore.Routing;

namespace Moderato.AspNetCore.Bff;

// Endpoints under /bff of a package on top of the BFF (singleton).
internal interface IBffEndpoints
{
    void Map(RouteGroupBuilder bff);
}
