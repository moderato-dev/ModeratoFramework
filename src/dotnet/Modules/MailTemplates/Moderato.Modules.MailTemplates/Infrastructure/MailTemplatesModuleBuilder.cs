using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Mail.Abstractions;
using Moderato.Modules.MailTemplates.Application;
using Moderato.Modules.MailTemplates.Domain;

namespace Moderato.Modules.MailTemplates.Infrastructure;

/// <summary>The host's settings of the mail template module: its database, the languages and who may change which
/// mail.</summary>
public sealed class MailTemplatesModuleBuilder
{
    private readonly Dictionary<string, MailTextEditors> _editors = new(StringComparer.Ordinal);

    private IReadOnlyList<string> _languages = [];

    private MailTextEditors? _otherEditors;

    internal MailTemplatesModuleBuilder()
    {
    }

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    /// <summary>The languages an admin can change a text in: those of the app.</summary>
    /// <param name="languages">Their codes (<c>nl</c>, <c>en</c>).</param>
    /// <returns>This builder.</returns>
    public MailTemplatesModuleBuilder UseLanguages(params IEnumerable<string> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        _languages = [.. languages.Distinct(StringComparer.Ordinal)];
        return this;
    }

    /// <summary>Who may change the text of this mail.</summary>
    /// <typeparam name="TTemplate">The mail type; its text is Markdown.</typeparam>
    /// <param name="editors">Who.</param>
    /// <returns>This builder.</returns>
    public MailTemplatesModuleBuilder EditableBy<TTemplate>(MailTextEditors editors)
        where TTemplate : class, IMailTemplate<TTemplate>, IMarkdownMail
    {
        _editors[TTemplate.Name] = editors;
        return this;
    }

    /// <summary>Who may change the mails that are not named with <see cref="EditableBy{TTemplate}"/>. Without this
    /// choice the app does not start while such a mail exists.</summary>
    /// <param name="editors">Who.</param>
    /// <returns>This builder.</returns>
    public MailTemplatesModuleBuilder OthersEditableBy(MailTextEditors editors)
    {
        _otherEditors = editors;
        return this;
    }

    /// <summary>The module's database by connection string name (<c>ConnectionStrings:&lt;name&gt;</c>).</summary>
    /// <param name="name">The name.</param>
    /// <param name="sqlServer">SQL Server options.</param>
    /// <param name="fallbackName">The name to use when the first is missing: often the application's database.</param>
    /// <returns>This builder.</returns>
    public MailTemplatesModuleBuilder UseSqlServerConnectionString(
        string name,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null,
        string? fallbackName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Database = (provider, options) =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString(name)
                ?? (fallbackName is null ? null : configuration.GetConnectionString(fallbackName))
                ?? throw new InvalidOperationException(
                    $"The mail template module's connection string '{name}'"
                    + $"{(fallbackName is null ? "" : $" (or '{fallbackName}')")} is missing.");
            options.UseSqlServer(connectionString, sqlServer);
        };
        return this;
    }

    internal EditableMailChoices BuildChoices() => new(_languages, _editors, _otherEditors);

    internal void Validate()
    {
        if (Database is null)
        {
            throw new InvalidOperationException(
                "The mail template module has no database: add texts.UseSqlServerConnectionString(name).");
        }

        if (_languages.Count == 0
            || _languages.Any(language => language.Length is 0 or > MailTextVersion.LanguageMaxLength))
        {
            throw new InvalidOperationException(
                "The mail template module has no languages: add texts.UseLanguages(\"en\", \"nl\").");
        }
    }
}
