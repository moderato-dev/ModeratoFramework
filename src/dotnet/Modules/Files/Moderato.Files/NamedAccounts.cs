using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Moderato.Files;

/// <summary>For adapter packages: the options of the default account from the adapter's section, those of a named
/// account from <c>Accounts:&lt;name&gt;</c> under it.</summary>
/// <typeparam name="TOptions">The account options of the adapter.</typeparam>
/// <param name="section">The adapter's configuration section.</param>
/// <param name="bind">Reads one account.</param>
public sealed class NamedAccounts<TOptions>(
    IConfigurationSection section,
    Action<IConfigurationSection, TOptions> bind
) : IConfigureNamedOptions<TOptions>
    where TOptions : class
{
    /// <inheritdoc/>
    public void Configure(string? name, TOptions options) =>
        bind(string.IsNullOrEmpty(name) ? section : section.GetSection($"Accounts:{name}"), options);

    /// <inheritdoc/>
    public void Configure(TOptions options) => Configure(Options.DefaultName, options);
}
