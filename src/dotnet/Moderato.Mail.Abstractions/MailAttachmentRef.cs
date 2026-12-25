namespace Moderato.Mail.Abstractions;

/// <summary>A file of the files package to attach (ML-19). Only the reference is stored; the file must be
/// <c>Clean</c> when the mail is sent.</summary>
/// <param name="OwnerType">The entity type of the file's owner.</param>
/// <param name="OwnerId">The entity ID of the file's owner.</param>
/// <param name="FileId">The file ID.</param>
public sealed record MailAttachmentRef(string OwnerType, string OwnerId, Guid FileId);
