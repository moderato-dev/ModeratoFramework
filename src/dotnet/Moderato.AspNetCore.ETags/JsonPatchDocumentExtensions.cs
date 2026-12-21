using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson;
using Microsoft.AspNetCore.JsonPatch.SystemTextJson.Operations;
using Moderato.Results;

namespace Moderato.AspNetCore.ETags;

/// <summary>
/// PATCH by the Moderato rule: every <c>replace</c> follows a <c>test</c> of its field (or a parent) on the value the
/// client read. Concurrency per field, without <c>If-Match</c>.
/// </summary>
public static class JsonPatchDocumentExtensions
{
    /// <summary>
    /// Checks the document, evaluates every <c>test</c> against <paramref name="current"/>, and only when all hold
    /// applies the <c>replace</c> operations to a copy. Works on the JSON form with the document's serializer options
    /// (the app's JSON options when bound from a request), so typed IDs, records with <c>init</c>/<c>required</c>
    /// properties and converters behave as in a request body. <paramref name="current"/> is never changed.
    /// </summary>
    /// <typeparam name="TModel">The patch model: the patchable fields of the resource.</typeparam>
    /// <param name="patch">The request's patch document.</param>
    /// <param name="current">The resource's current values.</param>
    /// <returns>
    /// The patched copy; <see cref="PatchConflictError"/> naming every failing <c>test</c> (409); or
    /// <see cref="InvalidPatchError"/> (400) for a missing <c>test</c>, another operation, an unknown path or a wrong
    /// value.
    /// </returns>
    public static Result<TModel, PatchError> ApplyWithTests<TModel>(
        this JsonPatchDocument<TModel> patch,
        TModel current)
        where TModel : class
    {
        ArgumentNullException.ThrowIfNull(patch);
        ArgumentNullException.ThrowIfNull(current);

        var options = patch.SerializerOptions ?? JsonSerializerOptions.Web;
        var comparison = options.PropertyNameCaseInsensitive
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;
        if (CheckRules(patch.Operations, comparison) is { } invalid)
            return (PatchError)invalid;

        var document = JsonSerializer.SerializeToNode(current, options)
            ?? throw new ArgumentException("The current model serializes to null.", nameof(current));
        var conflicts = new List<string>();
        foreach (var operation in patch.Operations)
        {
            if (Location.Find(document, operation.path, comparison) is not { } location)
                return (PatchError)new InvalidPatchError(operation.path, InvalidPatchError.PathNotFound);

            if (operation.OperationType == OperationType.Test)
            {
                if (!JsonNode.DeepEquals(location.Value, ToNode(operation.value, options)) && !conflicts.Contains(
                    operation.path))
                    conflicts.Add(operation.path);
            }
            else
            {
                location.Replace(ToNode(operation.value, options));
            }
        }

        if (conflicts.Count > 0)
            return (PatchError)new PatchConflictError(conflicts);

        try
        {
            return document.Deserialize<TModel>(options) ?? throw new JsonException("The patched model is null.");
        }
        catch (JsonException exception)
        {
            return (PatchError)new InvalidPatchError(
                OffendingPath(patch.Operations, exception.Path, comparison),
                InvalidPatchError.ValueInvalid);
        }
    }

    private static InvalidPatchError? CheckRules<TModel>(
        List<Operation<TModel>> operations,
        StringComparison comparison)
        where TModel : class
    {
        var tested = new List<string>();
        foreach (var operation in operations)
        {
            switch (operation.OperationType)
            {
                case OperationType.Test:
                    tested.Add(operation.path);
                    break;
                case OperationType.Replace when !tested.Any(path => IsSameOrParent(path, operation.path, comparison)):
                    return new InvalidPatchError(operation.path, InvalidPatchError.TestMissing);
                case OperationType.Replace:
                    break;
                default:
                    return new InvalidPatchError(
                        operation.path ?? string.Empty,
                        InvalidPatchError.OperationNotSupported);
            }
        }

        return null;
    }

    private static bool IsSameOrParent(string parent, string path, StringComparison comparison) =>
        path.Equals(parent, comparison)
        || (path.Length > parent.Length && path[parent.Length] == '/' && path.StartsWith(parent, comparison));

    private static JsonNode? ToNode(object? value, JsonSerializerOptions options) =>
        value is null ? null : JsonSerializer.SerializeToNode(value, value.GetType(), options);

    // "$.address.city" or "$.tags[1]" → the replace that wrote it (same path, parent or child).
    private static string OffendingPath<TModel>(
        List<Operation<TModel>> operations,
        string? jsonPath,
        StringComparison comparison)
        where TModel : class
    {
        var pointer = (jsonPath ?? "$").TrimStart('$').Replace('.', '/').Replace(
            "[",
            "/",
            StringComparison.Ordinal).Replace(
            "]",
            string.Empty,
            StringComparison.Ordinal);
        var replaces = operations.Where(operation => operation.OperationType == OperationType.Replace).Select(
            operation => operation.path).ToList();
        return replaces.LastOrDefault(
            path => IsSameOrParent(path, pointer, comparison) || IsSameOrParent(pointer, path, comparison))
            ?? replaces.FirstOrDefault()
            ?? string.Empty;
    }

    /// <summary>A JSON Pointer (RFC 6901) target inside the document: its value and how to replace it.</summary>
    private sealed class Location(
        JsonNode parent,
        string? name,
        int index
    )
    {
        public JsonNode? Value => name is null ? parent.AsArray()[index] : parent.AsObject()[name];

        public static Location? Find(JsonNode document, string? pointer, StringComparison comparison)
        {
            if (string.IsNullOrEmpty(pointer) || pointer[0] != '/')
                return null;

            var segments = pointer[1..].Split('/').Select(Unescape).ToArray();
            JsonNode? node = document;
            for (var i = 0; i < segments.Length - 1 && node is not null; i++)
            {
                node = Child(node, segments[i], comparison)?.Value;
            }

            return node is null ? null : Child(node, segments[^1], comparison);
        }

        public void Replace(JsonNode? value)
        {
            if (name is null)
                parent.AsArray()[index] = value;
            else
                parent.AsObject()[name] = value;
        }

        private static Location? Child(JsonNode node, string segment, StringComparison comparison)
        {
            if (node is JsonObject json)
            {
                var name = json.Select(property => property.Key).FirstOrDefault(
                    key => key.Equals(segment, StringComparison.Ordinal))
                    ?? json.Select(property => property.Key).FirstOrDefault(key => key.Equals(segment, comparison));
                return name is null ? null : new Location(json, name, -1);
            }

            return node is JsonArray array
                && int.TryParse(segment, NumberStyles.None, CultureInfo.InvariantCulture, out var index)
                && index < array.Count
                ? new Location(array, null, index)
                : null;
        }

        private static string Unescape(string segment) =>
            segment.Replace("~1", "/", StringComparison.Ordinal).Replace("~0", "~", StringComparison.Ordinal);
    }
}
