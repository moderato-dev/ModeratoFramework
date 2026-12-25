using Microsoft.Extensions.DependencyInjection;
using Moderato.Mail;
using Moderato.Mail.Abstractions;

namespace Moderato.Modules.Identity.AccountMail.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class WritingTheMails(
    MailDatabase database
) : IClassFixture<MailDatabase>
{
    private const string Link = "https://app.test/account/accept-invitation#token";

    // The app has no line for the Markdown mails: the feature brings the renderer.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_mails_are_written_without_a_line_in_the_app(bool hasAccountMails)
    {
        await using var app = await MailApp.StartAsync(
            database.Database.ConnectionString,
            hasAccountMails,
            invitations: hasAccountMails ? null : InvitationAcceptance.OnlyInvitedAddress);
        await using var scope = app.Services.CreateAsyncScope();
        IMailTemplate mail = hasAccountMails
            ? new ResetPasswordMail("Ada", Link)
            : new InvitationMail("Grace", "Contoso", Link, "1 January");

        var written = await scope.ServiceProvider.GetRequiredService<IMailRenderer>().RenderAsync(
            mail,
            Context(),
            TestContext.Current.CancellationToken);

        Assert.Contains(Link, written.Text, StringComparison.Ordinal);
    }

    private static MailContext Context()
    {
        var home = new Uri("https://app.test/");
        return new MailContext(
            new Moderato.Mail.Abstractions.MailApp("Test", home),
            null,
            new MailRecipientContext("Ada", "en", "UTC"),
            new MailLinks(home, home, home, null),
            new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero),
            new MailSenderContext("system", "Test", "noreply@app.test"));
    }
}
