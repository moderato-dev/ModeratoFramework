using System.Collections;
using Moderato.Results;

namespace Moderato.AspNetCore.ETags;

internal static class ETagMessages
{
    public static IReadOnlyDictionary<string, object?>? GetParameters(DomainError error) => error switch
    {
        PatchConflictError e => new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["fields"] = new FieldList(e.Fields)
        },
        InvalidPatchError e => new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["path"] = e.Path,
            ["reason"] = e.Reason
        },
        _ => null,
    };

    private sealed class FieldList(
        IReadOnlyList<string> fields
    ) : IReadOnlyList<string>
    {
        public int Count => fields.Count;

        public string this[int index] => fields[index];

        public IEnumerator<string> GetEnumerator() => fields.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

        public override string ToString() => string.Join(", ", fields);
    }
}
