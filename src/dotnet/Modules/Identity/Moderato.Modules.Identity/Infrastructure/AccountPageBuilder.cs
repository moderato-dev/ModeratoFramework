using System.Text.RegularExpressions;
using Moderato.Contracts;
using Moderato.Modules.Identity.Application;

namespace Moderato.Modules.Identity.Infrastructure;

/// <summary>The account page of the users: see <see cref="IdentityModuleBuilder.AddAccountPage"/>.</summary>
public sealed partial class AccountPageBuilder
{
    private readonly List<ProfileField> _fields = [];
    private bool _hasAvatars;

    internal AccountPageBuilder()
    {
    }

    /// <summary>Adds a text field of the app to the profile: on the account page, in the API and in
    /// <c>IUserProfiles</c>. The order of the calls is the order on the page.</summary>
    /// <param name="key">The key, camelCase (<c>jobTitle</c>); it stays the same for good.</param>
    /// <param name="label">The label in the base language. Translate it as <c>profile.&lt;key&gt;</c> in the app's
    /// texts of the web app.</param>
    /// <param name="maxLength">The most characters, at most <see cref="StringLengths.Description"/>.</param>
    /// <param name="isRequired">The profile cannot be saved without it; a sign-in does not ask for it.</param>
    /// <exception cref="ArgumentException">The key is not camelCase, too long or added twice.</exception>
    public AccountPageBuilder AddProfileField(
        string key,
        string label,
        int maxLength = StringLengths.Default,
        bool isRequired = false)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxLength, StringLengths.Description);
        if (!KeyRegex().IsMatch(key) || key.Length > StringLengths.Code)
            throw new ArgumentException($"'{key}' is not a camelCase key (jobTitle).", nameof(key));

        if (_fields.Exists(field => field.Key == key))
            throw new ArgumentException($"Profile field '{key}' is added twice.", nameof(key));

        _fields.Add(new ProfileField(key, label, maxLength, isRequired));
        return this;
    }

    /// <summary>Users can upload an avatar (PNG, JPEG or WebP, at most 2 MB). The host also adds file storage
    /// (<c>AddModeratoFiles</c>, container <c>avatars</c>) and the files module, used by <c>identity</c>.</summary>
    public AccountPageBuilder AllowAvatars()
    {
        _hasAvatars = true;
        return this;
    }

    internal AccountPage Build() => new([.. _fields], _hasAvatars);

    [GeneratedRegex(@"^[a-z][a-zA-Z0-9]*\z", RegexOptions.CultureInvariant)]
    private static partial Regex KeyRegex();
}
