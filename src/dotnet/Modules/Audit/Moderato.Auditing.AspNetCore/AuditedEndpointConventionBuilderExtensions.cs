using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;

namespace Moderato.Auditing.AspNetCore;

/// <summary>
/// Declarative audit of reads (ADR-0004): the endpoint's handler runs inside a scope = business action key + typed
/// parameters. A write begins its scope in the handler (<c>IAuditScopeFactory.Begin</c>). Parameters are bound by an
/// explicit lambda over the endpoint's arguments: the author picks what is audited, no personal data by accident.
/// </summary>
public static class AuditedEndpointConventionBuilderExtensions
{
    /// <summary>The scope extension that lists the ids a read showed, comma separated.</summary>
    public const string ShownIds = "shownIds";

    private const string KeyPrefix = "audit.";

    /// <summary>Audits a read, fail-closed: the scope begins only when the module's policy sets
    /// <paramref name="entityType"/> to <see cref="AuditLevel.Reads"/> (decided once, when the endpoint is built);
    /// otherwise the endpoint has no filter. When it does, one record of the action is stored in the module's outbox in
    /// its own small transaction before the response is returned; if that fails, the read fails and no data is
    /// returned.</summary>
    public static RouteHandlerBuilder AuditedRead<TArgument>(
        this RouteHandlerBuilder builder,
        string key,
        string moduleName,
        string entityType,
        Func<TArgument, Dictionary<string, AuditValue>> parameters) =>
        builder.AuditedRead(key, moduleName, entityType, parameters, (object _) => []);

    /// <summary>The same, and the record names the ids that were shown (<c>shownIds</c>, also when a list shows
    /// many): <c>.AuditedRead(..., (StatementPage page) => page.Items.Select(i => i.Id.ToString()))</c>. The handler's
    /// result (the value of <c>Results.Ok(value)</c>, or the returned object, also inside a <c>Results&lt;...&gt;</c>)
    /// must be a <typeparamref name="TResult"/>; an error result (not 2xx) is returned as it is, with no ids
    /// shown.</summary>
    public static RouteHandlerBuilder AuditedRead<TArgument, TResult>(
        this RouteHandlerBuilder builder,
        string key,
        string moduleName,
        string entityType,
        Func<TArgument, Dictionary<string, AuditValue>> parameters,
        Func<TResult, IEnumerable<string>> shown)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        ArgumentNullException.ThrowIfNull(shown);
        return AddScope(
            builder,
            key,
            ReadShowing(key, moduleName, entityType, shown),
            FromArgument(parameters));
    }

    /// <summary>The same for a read without parameters, e.g. a list: only the ids that were shown are
    /// recorded.</summary>
    public static RouteHandlerBuilder AuditedReadShowing<TResult>(
        this RouteHandlerBuilder builder,
        string key,
        string moduleName,
        string entityType,
        Func<TResult, IEnumerable<string>> shown)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        ArgumentNullException.ThrowIfNull(shown);
        return AddScope(
            builder,
            key,
            ReadShowing(key, moduleName, entityType, shown),
            parameters: null);
    }

    // Results<Ok<T>, NotFound> wraps the result it holds.
    private static object? Unwrap(object? result)
    {
        while (result is INestedHttpResult nested)
            result = nested.Result;
        return result;
    }

    private static ReadOf ReadShowing<TResult>(
        string key,
        string moduleName,
        string entityType,
        Func<TResult, IEnumerable<string>> shown) =>
        new(
            moduleName,
            entityType,
            result => result is TResult value ? shown(value) : throw new InvalidOperationException(
                $"AuditedRead '{key}' expects a {typeof(TResult).Name} result to list the shown ids."));

    private static Func<EndpointFilterInvocationContext, Dictionary<string, AuditValue>> FromArgument<TArgument>(
        Func<TArgument, Dictionary<string, AuditValue>> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return call =>
        {
            var matches = call.Arguments.OfType<TArgument>().Take(2).ToList();
            return matches.Count == 1
                ? parameters(matches[0])
                : throw new InvalidOperationException(
                    $"The audit parameters read the endpoint's {typeof(TArgument).Name} argument, but it has "
                    + $"{(matches.Count == 0 ? "none" : "more than one")}. "
                    + "Give the endpoint one argument of that type.");
        };
    }

    private sealed record ReadOf(string Module, string Entity, Func<object?, IEnumerable<string>> Shown);

    private static RouteHandlerBuilder AddScope(
        RouteHandlerBuilder builder,
        string key,
        ReadOf read,
        Func<EndpointFilterInvocationContext, Dictionary<string, AuditValue>>? parameters)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!key.StartsWith(KeyPrefix, StringComparison.Ordinal) || key.Length == KeyPrefix.Length)
            throw new ArgumentException($"An audit key reads 'audit.<area>.<action>', not '{key}'.", nameof(key));

        return builder.WithMetadata(new AuditedMetadata(key)).AddEndpointFilterFactory((factory, next) =>
        {
            var services = factory.ApplicationServices;
            if (services.GetRequiredService<IAuditPolicy>().GetLevel(read.Module, read.Entity) != AuditLevel.Reads)
                return next;

            var scopes = services.GetRequiredService<IAuditScopeFactory>();
            return async call =>
            {
                using var scope = scopes.Begin(key, parameters?.Invoke(call), AuditCategory.Read);
                var result = await next(call);
                var unwrapped = Unwrap(result);

                // An error or empty answer (404, 403, 409, a ProblemDetails) shows nothing: pass it through.
                if (unwrapped is IStatusCodeHttpResult { StatusCode: < 200 or >= 300 }
                    or ForbidHttpResult or ChallengeHttpResult or RedirectHttpResult
                    or RedirectToRouteHttpResult)
                    return result;

                var shown = read
                    .Shown(unwrapped is IValueHttpResult { Value: { } value } ? value : unwrapped)
                    .ToList();
                if (shown.Count > 0)
                    scope.Extend(ShownIds, AuditValue.FromString(string.Join(',', shown)));

                // Fail-closed: when this throws, the caller gets an error and the data is dropped.
                await call.HttpContext.RequestServices.GetRequiredKeyedService<IAuditRecorder>(read.Module)
                    .RecordCurrentScopeAndSaveAsync(
                        read.Entity,
                        shown.Count == 1 ? shown[0] : null,
                        call.HttpContext.RequestAborted);
                return result;
            };
        });
    }
}
