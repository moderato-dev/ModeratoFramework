using Microsoft.Extensions.Hosting;
using Moderato.Migrations;
using Moderato.Modularity;

namespace Moderato.Modules.Mail.Tests;

public sealed class AddingTheMailModule
{
    [Fact]
    public void It_migrates_in_the_Mail_database() =>
        Assert.Equal(["Mail"], new MigratorBuilder().AddMail().Steps.Select(step => step.ConnectionStringName));

    [Fact]
    public void It_needs_the_modules_that_queue_mail_and_a_database()
    {
        var builder = Host.CreateEmptyApplicationBuilder(settings: null);

        var noModule = Assert.Throws<InvalidOperationException>(
            () => builder.AddMailModule(mail => mail.UseSqlServerConnectionString("Mail")));
        var noDatabase = Assert.Throws<InvalidOperationException>(
            () => builder.AddMailModule(mail => mail.UsedBy("identity")));
        var noSettings = Assert.Throws<InvalidOperationException>(() => builder.AddModule<MailModule>());

        Assert.Contains("UsedBy", noModule.Message, StringComparison.Ordinal);
        Assert.Contains("UseSqlServerConnectionString", noDatabase.Message, StringComparison.Ordinal);
        Assert.Contains("AddMailModule", noSettings.Message, StringComparison.Ordinal);
    }
}
