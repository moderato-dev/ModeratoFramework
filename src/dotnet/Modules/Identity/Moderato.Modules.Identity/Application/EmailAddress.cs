using System.Diagnostics.CodeAnalysis;
using System.Net.Mail;
using System.Text;
using Moderato.Contracts;

namespace Moderato.Modules.Identity.Application;

internal static class EmailAddress
{
    public static bool TryParse(string? text, [NotNullWhen(true)] out string? address)
    {
        address = text?.Trim() ?? "";
        if (address.Length <= StringLengths.Default
            && MailAddress.TryCreate(address, out var parsed)
            && parsed.Address == address)
            return true;

        address = null;
        return false;
    }

    // Only ASCII letters ignore case: Unicode folding would make different mailboxes equal.
    public static bool IsSame(string address, string other) =>
        string.Equals(address, other, StringComparison.Ordinal) || Ascii.EqualsIgnoreCase(address, other);
}
