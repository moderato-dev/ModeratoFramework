using Moderato.Settings.Abstractions;

namespace Banking.Application.Customers;

// <snippet:secret-setting-definition>
public sealed class SanctionsSettings
{
    public const string Section = "Banking:Sanctions";

    // a reference, never the key itself; null = not set
    public SecretReference? ApiKey { get; set; }
}
// </snippet:secret-setting-definition>
