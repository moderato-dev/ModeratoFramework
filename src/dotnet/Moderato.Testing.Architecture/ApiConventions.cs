using System.Collections;
using Moderato.Contracts;

namespace Moderato.Testing.Architecture;

/// <summary>
/// Convention tests on the API surface. They take the endpoints and the OpenAPI schemas as plain values, so any host or
/// generator can feed them.
/// </summary>
public static class ApiConventions
{
    private const string PagedRule = "List endpoints return PagedResult<T>.";
    private const string ETagRule = "A response with an ETag has a version property (integer) (ADR-0048).";
    private const string ExamplesRule = "Every contract property has an example.";

    /// <summary>
    /// Rule: a list endpoint returns <see cref="PagedResult{T}"/>. An endpoint is a list when it is declared as one
    /// (<see cref="EndpointDescriptor.IsList"/>) or its body is a bare collection (array, <see cref="IEnumerable"/>;
    /// not <see cref="string"/>, <c>byte[]</c> or a dictionary).
    /// </summary>
    /// <param name="endpoints">The endpoints.</param>
    public static void ListEndpointsReturnPagedResult(IEnumerable<EndpointDescriptor> endpoints)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        var offenders = endpoints
            .Where(
                endpoint => (endpoint.IsList || IsBareCollection(endpoint.ResponseType)) && !IsPagedResult(
                    endpoint.ResponseType))
            .Select(
                endpoint => $"{endpoint.Name} ({endpoint.HttpMethod} {endpoint.Route}) returns "
                    + $"{endpoint.ResponseType?.Name ?? "no body"}, not PagedResult<T>");

        Convention.Require(PagedRule, offenders);
    }

    /// <summary>
    /// Rule: every property of every contract schema in the generated OpenAPI document has an example.
    /// </summary>
    /// <param name="properties">The schema properties of the document.</param>
    public static void EveryContractPropertyHasAnExample(IEnumerable<SchemaProperty> properties)
    {
        ArgumentNullException.ThrowIfNull(properties);
        var offenders = properties.Where(property => !property.HasExample).Select(
            property => $"{property.Schema}.{property.Property} has no example");

        Convention.Require(ExamplesRule, offenders);
    }

    /// <summary>
    /// Rule: a response with an <c>ETag</c> carries the same version as an integer <c>version</c> property in its body,
    /// because clients send that property as <c>If-Match</c> (ADR-0048).
    /// </summary>
    /// <param name="responses">The responses with an ETag header of the generated OpenAPI document.</param>
    public static void ETagResponsesCarryAVersion(IEnumerable<ETagResponse> responses)
    {
        ArgumentNullException.ThrowIfNull(responses);
        var offenders = responses.Where(response => !response.HasVersion).Select(
            response => $"{response.Operation} sends an ETag but its response has no integer 'version' property");

        Convention.Require(ETagRule, offenders);
    }

    private static bool IsPagedResult(Type? type) =>
        type is { IsGenericType: true } && type.GetGenericTypeDefinition() == typeof(PagedResult<>);

    private static bool IsBareCollection(Type? type) =>
        type is not null
        && type != typeof(string)
        && type != typeof(byte[])
        && typeof(IEnumerable).IsAssignableFrom(type)
        && !typeof(IDictionary).IsAssignableFrom(type)
        && !type.GetInterfaces().Any(
            contract => contract.IsGenericType && contract.GetGenericTypeDefinition() == typeof(IDictionary<,>))
        && !(type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>));
}
