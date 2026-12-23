using System.Collections;
using System.Reflection;
using Microsoft.AspNetCore.OpenApi;

namespace Moderato.AspNetCore.OpenApi;

// The generator registers file-scoped transformer types: there is no public type to test for, so they are matched by
// name.
internal static class NativeXmlComments
{
    // Internal field of OpenApiOptions: the start-up tests in RequiringTheNativeXmlComments are the guard if it
    // changes.
    private static readonly FieldInfo? SchemaTransformers = typeof(OpenApiOptions).GetField(
        "SchemaTransformers",
        BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);

    // True when the framework no longer exposes the list: it cannot be checked.
    public static bool IsRegistered(OpenApiOptions options) =>
        SchemaTransformers?.GetValue(options) is not IEnumerable transformers
        || transformers.Cast<object>().Any(
            transformer => transformer.GetType().Name.EndsWith(
                "XmlCommentSchemaTransformer",
                StringComparison.Ordinal));
}
