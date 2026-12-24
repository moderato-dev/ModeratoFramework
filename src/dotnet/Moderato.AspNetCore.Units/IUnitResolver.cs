using Microsoft.AspNetCore.Http;
using Moderato.Units.Primitives;

namespace Moderato.AspNetCore.Units;

/// <summary>An own way of the app to name the unit of a request, next to or instead of the path: a header, a route
/// value. Scoped; registered with <c>UseResolver&lt;T&gt;()</c>. It only reads the request: the framework looks the unit
/// up in the tenant and refuses two answers that differ.</summary>
public interface IUnitResolver
{
    /// <summary>Reads which unit the request names.</summary>
    /// <param name="context">The request.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>The unit, or <see langword="null"/> when the request names none.</returns>
    ValueTask<UnitId?> ResolveAsync(HttpContext context, CancellationToken cancellationToken);
}
