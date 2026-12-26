using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Moderato.AspNetCore.Bff;

// /bff/sessions: the user's own sessions and sign-in history, in the tenant of the request.
internal static class UserSessionEndpoints
{
    public static void Map(RouteGroupBuilder bff)
    {
        var group = bff.MapGroup(BffDefaults.SessionsSegment).RequireBffCsrfHeader();
        // Delegate: with only the HttpContext it would be a RequestDelegate, which drops the result.
        group.MapGet("", (Delegate)ListAsync);
        group.MapDelete("", EndAllAsync);
        group.MapDelete("/{id:guid}", EndAsync);
    }

    private static async Task<IResult> ListAsync(HttpContext context)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (context.User.FindFirst(BffClaims.Subject)?.Value is not { } userId)
            return TypedResults.Unauthorized();

        var current = KeptSessions.SessionIdOf(context.User);
        return TypedResults.Ok(new OwnSessionsResponse(
        [
            .. (await KeptSessions.ListAsync(context, userId)).Select(session => new OwnSession(
                session.Id,
                session.Scheme,
                session.SignedInAt,
                session.LastSeenAt,
                session.IsOpen,
                session.SessionId == current,
                session.UserAgent,
                session.IpAddress)),
        ]));
    }

    private static Task<IResult> EndAsync(HttpContext context, Guid id) =>
        EndChosenAsync(context, session => session.Id == id);

    private static Task<IResult> EndAllAsync(
        HttpContext context,
        [FromQuery(Name = "keepCurrent")] bool isCurrentKept = false)
    {
        var current = KeptSessions.SessionIdOf(context.User);
        return EndChosenAsync(context, session => !isCurrentKept || session.SessionId != current);
    }

    // Only out of the user's own sessions: the ID of somebody else's ends nothing.
    private static async Task<IResult> EndChosenAsync(
        HttpContext context,
        Func<UserSession, bool> isChosen)
    {
        if (context.User.FindFirst(BffClaims.Subject)?.Value is not { } userId)
            return TypedResults.Unauthorized();

        var ended = (await KeptSessions.ListAsync(context, userId))
            .Where(session => session.IsOpen && isChosen(session))
            .Select(session => session.SessionId)
            .ToList();
        if (ended.Count > 0)
        {
            await KeptSessions.EndAsync(context, ended);
            await BffSecurityEvents.SessionsEndedAsync(context, ended.Count);
        }

        return TypedResults.NoContent();
    }
}

internal sealed record OwnSessionsResponse(IReadOnlyList<OwnSession> Sessions);

internal sealed record OwnSession(
    Guid Id,
    string Scheme,
    DateTimeOffset SignedInAt,
    DateTimeOffset LastSeenAt,
    bool IsOpen,
    bool IsCurrent,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? UserAgent,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? IpAddress
);
