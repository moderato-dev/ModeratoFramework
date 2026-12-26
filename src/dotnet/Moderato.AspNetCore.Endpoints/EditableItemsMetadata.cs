namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// Endpoint metadata: the items of the list this endpoint returns are edited one by one (PATCH/PUT with
/// <c>If-Match</c>), so each item carries an integer <c>version</c> (ADR-0048). The OpenAPI document shows it as the
/// operation extension <see cref="ExtensionName"/>, where <c>ApiConventions.ETagResponsesCarryAVersion</c> reads it.
/// </summary>
public sealed class EditableItemsMetadata
{
    /// <summary>The name of the operation extension in the OpenAPI document.</summary>
    public const string ExtensionName = "x-moderato-editable-items";

    private EditableItemsMetadata()
    {
    }

    /// <summary>The one instance.</summary>
    public static EditableItemsMetadata Instance { get; } = new();
}
