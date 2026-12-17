using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.Identity;

/// <summary>
/// The id of an app user (ADR-0036): the session's <c>sub</c>, <c>ICurrentUser.UserId</c> and the shell's <c>user.id</c>.
/// A time-ordered GUID (<c>New(TimeProvider)</c>); text is the GUID's <c>D</c> format.
/// </summary>
/// <param name="Value">The GUID.</param>
[StronglyTypedId(GuidKind.V7)]
public readonly partial record struct AppUserId(Guid Value);
