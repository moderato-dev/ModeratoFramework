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
        group.MapGet("", ListAsync);
        group.MapDelete("", EndAllAsync);
        group.MapDelete("/{id:guid}", EndAsync);
    }

    private static async Task<IResult> ListAsync(HttpContext context, IUserSessions sessions)
    {
        context.Response.Headers.CacheControl = "no-store";
        if (context.User.FindFirst(BffClaims.Subject)?.Value is not { } userId)
            return TypedResults.Unauthorized();

        var current = KeptSessions.SessionIdOf(context.User);
        return TypedResults.Ok(new OwnSessionsResponse(
        [
            .. (await sessions.ListAsync(userId, context.RequestAborted)).Select(session => new OwnSession(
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

    private static Task<IResult> EndAsync(HttpContext context, IUserSessions sessions, Guid id) =>
        EndChosenAsync(context, sessions, session => session.Id == id);

    private static Task<IResult> EndAllAsync(
        HttpContext context,
        IUserSessions sessions,
        [FromQuery(Name = "keepCurrent")] bool isCurrentKept = false)
    {
        var current = KeptSessions.SessionIdOf(context.User);
        return EndChosenAsync(context, sessions, session => !isCurrentKept || session.SessionId != current);
    }

    // Only out of the user's own sessions: the ID of somebody else's ends nothing.
    private static async Task<IResult> EndChosenAsync(
        HttpContext context,
        IUserSessions sessions,
        Func<UserSession, bool> isChosen)
    {
        if (context.User.FindFirst(BffClaims.Subject)?.Value is not { } userId)
            return TypedResults.Unauthorized();

        var ended = (await sessions.ListAsync(userId, context.RequestAborted))
            .Where(session => session.IsOpen && isChosen(session))
            .Select(session => session.SessionId)
            .ToList();
        if (ended.Count > 0)
        {
            await sessions.EndAsync(ended, context.RequestAborted);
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
