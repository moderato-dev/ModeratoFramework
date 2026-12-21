using System.Collections;
using System.Reflection;
using Microsoft.AspNetCore.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// Detects that ASP.NET Core's XML comment generator is wired into a document. The generator intercepts the host's
/// <c>AddOpenApi</c> call and registers file-scoped <c>XmlCommentSchemaTransformer</c> /
/// <c>XmlCommentOperationTransformer</c> types, so there is no public type to test for: the registered transformers are
/// matched by type name.
/// </summary>
internal static class NativeXmlComments
{
    // Internal field of OpenApiOptions: the start-up tests in RequiringTheNativeXmlComments are the guard if it
    // changes.
    private static readonly FieldInfo? SchemaTransformers = typeof(OpenApiOptions).GetField(
        "SchemaTransformers",
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    /// <summary>
    /// Whether the document has the generator's transformer; true when the framework no longer exposes the list (cannot
    /// be checked).
    /// </summary>
    public static bool IsRegistered(OpenApiOptions options) =>
        SchemaTransformers?.GetValue(options) is not IEnumerable transformers
        || transformers.Cast<object>().Any(
            transformer => transformer.GetType().Name.EndsWith(
                "XmlCommentSchemaTransformer",
                StringComparison.Ordinal));
}
