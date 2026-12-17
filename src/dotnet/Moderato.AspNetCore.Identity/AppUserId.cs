using System.Globalization;

namespace Moderato.AspNetCore.Identity;

/// <summary>The id of an app user (ADR-0036): the session's <c>sub</c>, <c>ICurrentUser.UserId</c> and the shell's <c>user.id</c>.</summary>
/// <param name="Value">The GUID.</param>
public readonly record struct AppUserId(Guid Value)
{
    /// <summary>A new, time-ordered id (GUID version 7).</summary>
    /// <param name="time">The clock.</param>
    /// <returns>The id.</returns>
    public static AppUserId New(TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        return new AppUserId(Guid.CreateVersion7(time.GetUtcNow()));
    }

    /// <summary>Parses the text of <see cref="ToString"/> (a session's <c>sub</c>).</summary>
    /// <param name="text">The text.</param>
    /// <param name="id">The id, when parsed.</param>
    /// <returns>Whether <paramref name="text"/> is an app user id.</returns>
    public static bool TryParse(string? text, out AppUserId id)
    {
        var isParsed = Guid.TryParseExact(text, "D", out var value);
        id = new AppUserId(value);
        return isParsed;
    }

    /// <summary>The id as text: the GUID's <c>D</c> format.</summary>
    /// <returns>The text.</returns>
    public override string ToString() => Value.ToString("D", CultureInfo.InvariantCulture);
}
