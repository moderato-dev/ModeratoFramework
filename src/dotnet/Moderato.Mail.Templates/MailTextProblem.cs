namespace Moderato.Mail.Templates;

/// <summary>Why a text of a mail cannot be used.</summary>
public enum MailTextProblemKind
{
    /// <summary>The subject or the body is empty.</summary>
    Empty,

    /// <summary>A placeholder or tag is not written correctly; <see cref="MailTextProblem.Name"/> says where.</summary>
    Syntax,

    /// <summary>The mail has no field with this name.</summary>
    UnknownField,

    /// <summary>A tag, filter or range that a text of an admin may not use.</summary>
    NotAllowed,

    /// <summary>HTML: a mail is written in Markdown.</summary>
    Html,

    /// <summary>With the data of the mail the text becomes too long, or takes too many steps.</summary>
    TooLong,

    /// <summary>A link that does nothing in a mail: only http, https, mailto and tel are sent.</summary>
    Link,
}

/// <summary>One problem in the text of a mail.</summary>
/// <param name="Kind">What is wrong.</param>
/// <param name="IsInSubject">In the subject; else in the body.</param>
/// <param name="Name">The field, filter or part of the text it is about.</param>
public sealed record MailTextProblem(MailTextProblemKind Kind, bool IsInSubject, string Name);
