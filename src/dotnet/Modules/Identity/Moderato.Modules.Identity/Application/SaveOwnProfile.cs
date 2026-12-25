using Moderato.Contracts;
using Moderato.Modules.Identity.Contracts;
using Moderato.Results;

namespace Moderato.Modules.Identity.Application;

internal sealed class SaveOwnProfile(
    IOwnAccountStore accounts,
    ReadOwnAccount reader,
    AccountPage page
)
{
    public async Task<Result<OwnAccountResponse, SaveOwnProfileError>> HandleAsync(
        SaveOwnProfileRequest request,
        long expectedVersion,
        CancellationToken cancellationToken)
    {
        if (await accounts.FindAsync(reader.UserId, cancellationToken) is not { } account)
            return (SaveOwnProfileError)new UserNotFoundError(reader.UserId);

        if (account.Profile.Version != expectedVersion)
            return (SaveOwnProfileError)new StaleVersionError(expectedVersion, account.Profile.Version);

        var name = request.Name.Trim();
        var fields = page.Fields.ToDictionary(
            field => field.Key,
            field => Normalized(request.Fields.GetValueOrDefault(field.Key)),
            StringComparer.Ordinal);
        if (RefusalOf(request, account, name, fields) is { } refusal)
            return refusal;

        account.Profile.Edit(Normalized(request.Language), Normalized(request.TimeZone), fields);
        var saved = await accounts.SaveAsync(account, name, cancellationToken);
        if (saved.IsFailure)
            return (SaveOwnProfileError)saved.Error;

        var response = await reader.GetAsync(cancellationToken);
        return response.IsSuccess ? response.Value : (SaveOwnProfileError)response.Error;
    }

    private SaveOwnProfileError? RefusalOf(
        SaveOwnProfileRequest request,
        OwnAccount account,
        string name,
        Dictionary<string, string?> fields)
    {
        if (name.Length is 0 or > StringLengths.Default)
            return new InvalidProfileNameError();

        if (account.IsNameFromProvider && name != account.Name)
            return new ProfileNameReadOnlyError();

        if (Normalized(request.Language) is { } language
            && !reader.Languages.Contains(language, StringComparer.Ordinal))
        {
            return new UnknownLanguageError(language);
        }

        if (Normalized(request.TimeZone) is { } timeZone && !IsIanaTimeZone(timeZone))
            return new UnknownTimeZoneError(timeZone);

        if (request.Fields.Keys.FirstOrDefault(key => !fields.ContainsKey(key)) is { } unknown)
            return new InvalidProfileFieldError(unknown);

        return page.Fields.FirstOrDefault(field => fields[field.Key] is { } value
            ? value.Length > field.MaxLength
            : field.IsRequired) is { } invalid
                ? new InvalidProfileFieldError(invalid.Key)
                : (SaveOwnProfileError?)null;
    }

    private static bool IsIanaTimeZone(string id) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) && zone.HasIanaId && zone.Id == id;

    private static string? Normalized(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
