using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace Moderato.Mail.Messaging;

// Stable: another purpose cannot decrypt the waiting mails.
internal sealed class DataProtectionMailVault(
    IDataProtectionProvider dataProtection
) : IMailVault
{
    private const string Purpose = "Moderato.Mail.Queue.v1";

    private readonly IDataProtector _protector = dataProtection.CreateProtector(Purpose);

    public string Protect(string plain) => _protector.Protect(plain);

    public string Unprotect(string protectedText)
    {
        try
        {
            return _protector.Unprotect(protectedText);
        }
        catch (CryptographicException exception)
        {
            throw new InvalidOperationException(
                "A waiting mail cannot be decrypted: the Data Protection keys are missing or it is damaged.",
                exception);
        }
    }
}
