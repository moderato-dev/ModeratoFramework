using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Notifications.Abstractions;
using Moderato.Modules.NotificationTemplates.Application;
using Moderato.Modules.NotificationTemplates.Domain;

namespace Moderato.Modules.NotificationTemplates.Infrastructure;

/// <summary>The host's settings of the notification template module: its database, the languages and who may change
/// which
/// notification type.</summary>
public sealed class NotificationTemplatesModuleBuilder
{
    private readonly Dictionary<string, TemplateTextEditors> _editors = new(StringComparer.Ordinal);

    private IReadOnlyList<string> _languages = [];

    private TemplateTextEditors? _otherEditors;

    internal NotificationTemplatesModuleBuilder()
    {
    }

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    /// <summary>The languages an admin can change a text in: those of the app.</summary>
    /// <param name="languages">Their codes (<c>nl</c>, <c>en</c>).</param>
    /// <returns>This builder.</returns>
    public NotificationTemplatesModuleBuilder UseLanguages(params IEnumerable<string> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        _languages = [.. languages.Distinct(StringComparer.Ordinal)];
        return this;
    }

    /// <summary>Who may change the texts of this notification type.</summary>
    /// <typeparam name="TType">The notification type.</typeparam>
    /// <param name="editors">Who.</param>
    /// <returns>This builder.</returns>
    public NotificationTemplatesModuleBuilder EditableBy<TType>(TemplateTextEditors editors)
        where TType : class, INotificationType<TType>
    {
        _editors[TType.Key] = editors;
        return this;
    }

    /// <summary>Who may change the types that are not named with <see cref="EditableBy{TType}"/>. Without this
    /// choice the app does not start while such a type exists.</summary>
    /// <param name="editors">Who.</param>
    /// <returns>This builder.</returns>
    public NotificationTemplatesModuleBuilder OthersEditableBy(TemplateTextEditors editors)
    {
        _otherEditors = editors;
        return this;
    }

    /// <summary>The module's database by connection string name (<c>ConnectionStrings:&lt;name&gt;</c>).</summary>
    /// <param name="name">The name.</param>
    /// <param name="sqlServer">SQL Server options.</param>
    /// <param name="fallbackName">The name to use when the first is missing: often the application's database.</param>
    /// <returns>This builder.</returns>
    public NotificationTemplatesModuleBuilder UseSqlServerConnectionString(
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
                    $"The notification template module's connection string '{name}'"
                    + $"{(fallbackName is null ? "" : $" (or '{fallbackName}')")} is missing.");
            options.UseSqlServer(connectionString, sqlServer);
        };
        return this;
    }

    internal EditableNotificationChoices BuildChoices() => new(_languages, _editors, _otherEditors);

    internal void Validate()
    {
        if (Database is null)
        {
            throw new InvalidOperationException(
                "The notification template module has no database: add texts.UseSqlServerConnectionString(name).");
        }

        if (_languages.Count == 0
            || _languages.Any(language => language.Length is 0 or > TemplateTextVersion.LanguageMaxLength))
        {
            throw new InvalidOperationException(
                "The notification template module has no languages: add texts.UseLanguages(\"en\", \"nl\").");
        }
    }
}
