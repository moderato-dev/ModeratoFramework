using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Auditing;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;

namespace Moderato.AspNetCore.Auditing;

/// <summary>
/// Declarative audit scopes (ADR-0004): the endpoint's handler runs inside a scope = business action key + typed
/// parameters. Parameters are bound by an explicit lambda over the endpoint's arguments, never by reflection over
/// request types: the author picks what is audited (no personal data by accident), and renames are compile errors.
/// </summary>
public static class AuditedEndpointConventionBuilderExtensions
{
    private const string KeyPrefix = "audit.";

    /// <summary>Runs the handler inside the audit scope <paramref name="key"/>
    /// (<c>audit.&lt;area&gt;.&lt;action&gt;</c>), without parameters.</summary>
    public static RouteHandlerBuilder Audited(this RouteHandlerBuilder builder, string key) =>
        builder.Audited(key, AuditCategory.Change);

    /// <summary>The same, for an action of another category; it decides who may read the records.</summary>
    public static RouteHandlerBuilder Audited(this RouteHandlerBuilder builder, string key, AuditCategory category) =>
        AddScope(builder, key, category, readOf: null, parameters: null);

    /// <summary>Runs the handler inside the audit scope <paramref name="key"/> with parameters from the endpoint's one
    /// argument of type <typeparamref name="TArgument"/>: <c>.Audited("audit.accounts.opened", (OpenAccountRequest r)
    /// => new() { ["accountName"] = r.Name })</c>.</summary>
    public static RouteHandlerBuilder Audited<TArgument>(
        this RouteHandlerBuilder builder,
        string key,
        Func<TArgument, Dictionary<string, AuditValue>> parameters) =>
        builder.Audited(key, AuditCategory.Change, parameters);

    /// <summary>The same, for an action of another category; it decides who may read the records.</summary>
    public static RouteHandlerBuilder Audited<TArgument>(
        this RouteHandlerBuilder builder,
        string key,
        AuditCategory category,
        Func<TArgument, Dictionary<string, AuditValue>> parameters) =>
        AddScope(builder, key, category, readOf: null, FromArgument(parameters));

    /// <summary>Runs the handler inside the audit scope <paramref name="key"/> with parameters from the call, for
    /// parameters from several arguments: <c>call => new() { ["customerId"] = call.GetArgument&lt;long&gt;(0)
    /// }</c>.</summary>
    public static RouteHandlerBuilder Audited(
        this RouteHandlerBuilder builder,
        string key,
        Func<EndpointFilterInvocationContext, Dictionary<string, AuditValue>> parameters) =>
        builder.Audited(key, AuditCategory.Change, parameters);

    /// <summary>The same, for an action of another category; it decides who may read the records.</summary>
    public static RouteHandlerBuilder Audited(
        this RouteHandlerBuilder builder,
        string key,
        AuditCategory category,
        Func<EndpointFilterInvocationContext, Dictionary<string, AuditValue>> parameters)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        return AddScope(builder, key, category, readOf: null, parameters);
    }

    /// <summary>Audits a read: the scope begins only when the module's policy sets <paramref name="entityType"/> to
    /// <see cref="AuditLevel.Reads"/> (decided once, when the endpoint is built); otherwise the endpoint has no
    /// filter.</summary>
    public static RouteHandlerBuilder AuditedRead<TArgument>(
        this RouteHandlerBuilder builder,
        string key,
        string moduleName,
        string entityType,
        Func<TArgument, Dictionary<string, AuditValue>> parameters)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(moduleName);
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        return AddScope(builder, key, AuditCategory.Read, (moduleName, entityType), FromArgument(parameters));
    }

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
                    + "Use .Audited(key, call => ...) and pick the argument by position.");
        };
    }

    private static RouteHandlerBuilder AddScope(
        RouteHandlerBuilder builder,
        string key,
        AuditCategory category,
        (string Module, string Entity)? readOf,
        Func<EndpointFilterInvocationContext, Dictionary<string, AuditValue>>? parameters)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!key.StartsWith(KeyPrefix, StringComparison.Ordinal) || key.Length == KeyPrefix.Length)
            throw new ArgumentException($"An audit key reads 'audit.<area>.<action>', not '{key}'.", nameof(key));

        return builder.WithMetadata(new AuditedMetadata(key, category)).AddEndpointFilterFactory((factory, next) =>
        {
            var services = factory.ApplicationServices;
            if (readOf is { } read && services.GetRequiredService<IAuditPolicy>().GetLevel(
                read.Module,
                read.Entity) != AuditLevel.Reads)
                return next;

            var scopes = services.GetRequiredService<IAuditScopeFactory>();
            return async call =>
            {
                using var scope = scopes.Begin(key, parameters?.Invoke(call), category);
                return await next(call);
            };
        });
    }
}
