using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moderato.AspNetCore.Identity;
using Moderato.Contracts;
using Moderato.Notifications;
using Moderato.Results;

namespace Moderato.Modules.NotificationTemplates.Application;

internal sealed class ReadTemplateTexts(
    EditableNotifications types,
    ITemplateTextStore store,
    INotificationTextSource source,
    INotificationTranslator translator,
    IStringLocalizerFactory localizers,
    IServiceProvider services
)
{
    private readonly IStringLocalizer _texts = localizers.Create(typeof(ReadTemplateTexts));

    public async Task<TemplateTextListResponse> ListAsync(TemplateTextScope scope, CancellationToken ct)
    {
        var changed = await store.ChangedAsync(scope.TenantId, ct);
        return new TemplateTextListResponse
        {
            Languages = types.Languages,
            Types =
            [
                .. types.VisibleTo(scope.Editor).Select(type => new TemplateTextListItem
                {
                    TypeKey = type.Key,
                    Name = NameOf(type),
                    Description = type.Description,
                    CanEdit = types.IsEditableBy(type.Key, scope.Editor),
                    Channels =
                    [
                        .. type.Channels.Select(channel => new TemplateTextChannelItem
                        {
                            Channel = channel,
                            ChangedLanguages =
                            [
                                .. types.Languages.Where(
                                    language => changed.Contains(new ChangedText(type.Key, channel, language))),
                            ],
                        }),
                    ],
                }),
            ],
        };
    }

    public async Task<Result<TemplateTextResponse, TemplateTextNotFoundError>> GetAsync(
        TemplateTextScope scope,
        string typeKey,
        string channel,
        string language,
        CancellationToken ct)
    {
        if (types.Find(typeKey, channel, language, scope.Editor) is not { } type)
            return new TemplateTextNotFoundError(typeKey, channel, language);

        var stored = await store.CurrentAsync(scope.TenantId, typeKey, channel, language, ct);
        var original = OriginalOf(type, channel, language);
        var inUse = ((ChangedTemplateTexts)source).InUse(stored, typeKey);
        var text = inUse?.ToText() ?? original;
        return new TemplateTextResponse
        {
            TypeKey = type.Key,
            Name = NameOf(type),
            Description = type.Description,
            Channel = channel,
            Channels = type.Channels,
            Language = language,
            Languages = types.Languages,
            CanEdit = types.IsEditableBy(typeKey, scope.Editor),
            Title = text.Title,
            Body = text.Body,
            Origin = inUse.ToOrigin(),
            IsOutdated = inUse is not null && TryTemplateText.Check(type, text).Count > 0,
            OriginalTitle = original.Title,
            OriginalBody = original.Body,
            Version = stored.FirstOrDefault(version => version.TenantId == scope.TenantId)?.Number ?? 0,
            Fields = [.. NotificationTextRules.FieldsOf(type).Select(field => field.ToItem())],
        };
    }

    public async Task<Result<PagedResult<TemplateTextVersionItem>, TemplateTextNotFoundError>> VersionsAsync(
        TemplateTextScope scope,
        string typeKey,
        string channel,
        string language,
        PageRequest page,
        CancellationToken ct)
    {
        if (types.Find(typeKey, channel, language, scope.Editor) is null)
            return new TemplateTextNotFoundError(typeKey, channel, language);

        var versions = await store.VersionsAsync(scope.TenantId, typeKey, channel, language, page, ct);
        var names = await NamesAsync(versions.Items.Select(version => version.ChangedBy), ct);
        return versions.ToItems(names);
    }

    // The text in code, from a sample notification: translated as it is when it is sent.
    private NotificationTextOverride OriginalOf(NotificationTypeDefinition type, string channel, string language)
    {
        var message = NotificationTextRules.Sample(type).Compose(channel);
        return new NotificationTextOverride(
            translator.Translate(message.Title, language),
            translator.Translate(message.Body, language));
    }

    // An app gives a type a name per language with this key; else the key of the type.
    private string NameOf(NotificationTypeDefinition type) =>
        _texts[$"notification.{type.Key}.name"] is { ResourceNotFound: false } text ? text.Value : type.Key;

    private async Task<IReadOnlyDictionary<string, string>> NamesAsync(
        IEnumerable<string?> userIds,
        CancellationToken ct)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (services.GetService<IAppUserStore>() is not { } users)
            return names;

        foreach (var userId in userIds.OfType<string>().Distinct(StringComparer.Ordinal))
        {
            if (AppUserId.TryParse(userId, CultureInfo.InvariantCulture, out var id)
                && await users.FindByIdAsync(id, ct) is { } user)
                names[userId] = user.DisplayName;
        }

        return names;
    }
}
