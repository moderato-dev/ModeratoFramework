using Moderato.Results;

namespace Moderato.AspNetCore.ETags;

/// <summary>A <c>test</c> of the patch does not hold: the fields changed since the client read them (409).</summary>
/// <param name="Fields">The <c>path</c> of every failing <c>test</c>, as sent (<c>/name</c>).</param>
public sealed record PatchConflictError(IReadOnlyList<string> Fields) : StateConflictError("patch.conflict");

/// <summary>The patch document breaks the PATCH rules or does not fit the resource (400).</summary>
/// <param name="Path">The <c>path</c> of the offending operation, as sent.</param>
/// <param name="Reason">One of the reason constants of this type.</param>
public sealed record InvalidPatchError(string Path, string Reason) : InvalidError("patch.invalid")
{
    /// <summary>A <c>replace</c> without an earlier <c>test</c> of its field (or a parent of it).</summary>
    public const string TestMissing = "test-missing";

    /// <summary>An operation other than <c>test</c> and <c>replace</c>.</summary>
    public const string OperationNotSupported = "operation-not-supported";

    /// <summary>The resource has no such field.</summary>
    public const string PathNotFound = "path-not-found";

    /// <summary>The field cannot hold the value.</summary>
    public const string ValueInvalid = "value-invalid";
}

/// <summary>Why <see cref="JsonPatchDocumentExtensions.ApplyWithTests{TModel}"/> refused a patch.</summary>
public union PatchError(PatchConflictError, InvalidPatchError);
