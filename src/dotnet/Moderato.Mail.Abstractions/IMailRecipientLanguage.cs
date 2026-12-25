namespace Moderato.Mail.Abstractions;

/// <summary>Finds the language of the recipients of one kind: users from the user table, customers from the app's own
/// data or CMS. Register one per kind.</summary>
public interface IMailRecipientLanguage
{
    /// <summary>The recipient kind it answers for (<see cref="MailRecipient.Kind"/>).</summary>
    string RecipientKind { get; }

    /// <summary>The language of the recipient.</summary>
    /// <param name="recipient">The recipient.</param>
    /// <param name="cancellationToken">Cancels the lookup.</param>
    /// <returns>The language, or <see langword="null"/> when unknown (the app default applies).</returns>
    Task<string?> GetLanguageAsync(MailRecipient recipient, CancellationToken cancellationToken);
}

/// <summary>Gives mails the tenant variables (name, slug, branding). Optional: without it a mail has no
/// <see cref="MailContext.Tenant"/>.</summary>
public interface IMailTenantSource
{
    /// <summary>Reads the tenant.</summary>
    /// <param name="tenantId">The tenant ID.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The tenant, or <see langword="null"/> when it is gone.</returns>
    Task<MailTenant?> GetAsync(Guid tenantId, CancellationToken cancellationToken);
}
