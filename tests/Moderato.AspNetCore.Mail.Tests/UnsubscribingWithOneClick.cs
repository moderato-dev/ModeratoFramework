using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Mail;
using Moderato.Mail.Abstractions;

namespace Moderato.AspNetCore.Mail.Tests;

public sealed class UnsubscribingWithOneClick
{
    private static readonly MailRecipient Tim = MailRecipient.User("u1", "tim@example.com", "Tim");

    [Fact]
    public async Task A_post_to_the_address_switches_the_mail_off_without_page_sign_in_or_redirect()
    {
        await using var app = await StartAsync();
        var address = app.Tokens.Create(Tim, "app.news");

        var response = await app.Client.PostAsync(
            new Uri(address.PathAndQuery, UriKind.Relative),
            new StringContent("List-Unsubscribe=One-Click", Encoding.ASCII, "application/x-www-form-urlencoded"),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var done = Assert.Single(app.Handler.Requests);
        Assert.Equal(Tim, done.Recipient);
        Assert.Equal("app.news", done.Template);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?token=forged")]
    public async Task An_address_that_is_not_ours_is_refused_and_switches_nothing_off(string query)
    {
        await using var app = await StartAsync();

        var response = await app.Client.PostAsync(
            new Uri("/mail/unsubscribe" + query, UriKind.Relative),
            new StringContent(""),
            TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(app.Handler.Requests);
    }

    [Fact]
    public async Task A_get_does_not_unsubscribe()
    {
        await using var app = await StartAsync();
        var address = app.Tokens.Create(Tim, "app.news");

        var url = new Uri(address.PathAndQuery, UriKind.Relative);

        var response = await app.Client.GetAsync(url, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Empty(app.Handler.Requests);
    }

    private static async Task<TestApp> StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddOptions<MailOptions>().Configure(o => o.AppUrl = new Uri("https://app.test"));
        builder.Services.AddSingleton<IMailVault, PlainVault>();
        builder.Services.AddSingleton<MailUnsubscribeTokens>();
        builder.Services.AddSingleton<RecordingHandler>();
        builder.Services.AddSingleton<IMailUnsubscribeHandler>(p => p.GetRequiredService<RecordingHandler>());
        var app = builder.Build();
        app.MapMailUnsubscribe();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return new TestApp(app);
    }

    private sealed class TestApp(
        WebApplication app
    ) : IAsyncDisposable
    {
        public HttpClient Client { get; } = app.GetTestClient();

        public RecordingHandler Handler { get; } = app.Services.GetRequiredService<RecordingHandler>();

        public MailUnsubscribeTokens Tokens { get; } = app.Services.GetRequiredService<MailUnsubscribeTokens>();

        public async ValueTask DisposeAsync()
        {
            Client.Dispose();
            await app.DisposeAsync();
        }
    }

    private sealed class RecordingHandler : IMailUnsubscribeHandler
    {
        public List<MailUnsubscription> Requests { get; } = [];

        public Task UnsubscribeAsync(MailUnsubscription unsubscription, CancellationToken cancellationToken)
        {
            Requests.Add(unsubscription);
            return Task.CompletedTask;
        }
    }

    private sealed class PlainVault : IMailVault
    {
        public string Protect(string plain) => Convert.ToBase64String(Encoding.UTF8.GetBytes(plain));

        public string Unprotect(string protectedText) =>
            Encoding.UTF8.GetString(Convert.FromBase64String(protectedText));
    }
}
