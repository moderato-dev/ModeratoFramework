using System.Globalization;
using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Primitives;
using Moderato.Contracts;

namespace Moderato.AspNetCore.Endpoints;

/// <summary>Paging defaults for a <see cref="PageRequest"/> bound with <c>[AsParameters]</c>: ASP.NET Core binds an
/// absent value as 0, not the property initializer. Adds the initializer values, only where the request omits
/// them.</summary>
public static class PageDefaults
{
    /// <summary>Applies the paging defaults to the endpoints of <paramref name="builder"/> that take an
    /// <c>[AsParameters]</c> <see cref="PageRequest"/>. Module groups get it from
    /// <see cref="EndpointRouteBuilderExtensions.MapModules"/>.</summary>
    /// <typeparam name="TBuilder">The endpoint or group builder.</typeparam>
    /// <param name="builder">The endpoint or group.</param>
    public static TBuilder WithPageDefaults<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Add(endpoint =>
        {
            var defaults = endpoint.Metadata.OfType<MethodInfo>().FirstOrDefault() is { } method ? For(method) : [];
            if (defaults.Count == 0 || endpoint.RequestDelegate is not { } next)
                return;

            endpoint.RequestDelegate = context =>
            {
                AddMissing(context, defaults);
                return next(context);
            };
        });
        return builder;
    }

    internal static bool IsPaged(MethodInfo method) =>
        method.GetParameters().Any(parameter => typeof(PageRequest).IsAssignableFrom(parameter.ParameterType));

    private static List<KeyValuePair<string, string>> For(MethodInfo method) =>
        [.. method.GetParameters()
            .Where(
                parameter => parameter.IsDefined(typeof(AsParametersAttribute)) && typeof(PageRequest).IsAssignableFrom(
                    parameter.ParameterType))
            .SelectMany(parameter => InitializedValues(parameter.ParameterType))];

    private static IEnumerable<KeyValuePair<string, string>> InitializedValues(Type type)
    {
        if (type.IsAbstract || type.GetConstructor(Type.EmptyTypes) is null)
            return [];

        var instance = Activator.CreateInstance(type);
        return type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(
                property => property.CanWrite && property.GetIndexParameters().Length == 0
                    && property.PropertyType.IsValueType)
            .Select(property => (Property: property, Value: property.GetValue(instance)))
            .Where(item => item.Value is not null)   // null: a nullable property, optional for ASP.NET Core
            .Select(item => KeyValuePair.Create(
                item.Property.GetCustomAttribute<FromQueryAttribute>()?.Name ?? item.Property.Name,
                Convert.ToString(item.Value, CultureInfo.InvariantCulture) ?? string.Empty));
    }

    private static void AddMissing(HttpContext context, List<KeyValuePair<string, string>> defaults)
    {
        var query = context.Request.Query;
        if (defaults.TrueForAll(value => query.ContainsKey(value.Key)))
            return;

        var merged = query.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in defaults)
            merged.TryAdd(name, new StringValues(value));

        context.Features.Set<IQueryFeature>(new QueryFeature(new QueryCollection(merged)));
    }
}
