using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

// The parameters of the texts in locales/*.json.
internal static class IdentityErrorMessages
{
    public static IReadOnlyDictionary<string, object?>? GetParameters(DomainError error) => error switch
    {
        NewPasswordRefusedError e => new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["reason"] = e.Reason,
            ["rules"] = e.Rules,
        },
        _ => null,
    };
}
