using System.Globalization;
using System.Net;

namespace FakePsp;

public static class PaymentPage
{
    public static string Render(CheckoutSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        var amount = (session.AmountInCents / 100m).ToString("0.00", CultureInfo.InvariantCulture);
        var id = WebUtility.HtmlEncode(session.Id);
        var actions = session.Status == "open"
            ? $"""
              <form method="post" action="/sessions/{id}/pay"><button data-testid="psp-pay">Pay</button></form>
              <form method="post" action="/sessions/{id}/decline"><button data-testid="psp-decline">Decline</button></form>
              """
            : $"<p data-testid=\"psp-status-{WebUtility.HtmlEncode(
                session.Status)}\">This session is <strong>{WebUtility.HtmlEncode(session.Status)}</strong>.</p>";
        var back = session.Status != "open" && session.ReturnUrl is { } returnUrl
            ? $"""
              <p><a data-testid="psp-return" href="{WebUtility.HtmlEncode(returnUrl.AbsoluteUri)}">Back to the shop</a></p>
              """
            : string.Empty;
        return $"""
            <!DOCTYPE html>
            <html lang="en">
            <head><meta charset="utf-8"><title>FakePsp · {id}</title>
            <style>body{"{"}font-family:system-ui;max-width:28rem;margin:4rem auto{"}"} form{"{"}display:inline-block;margin-right:.5rem{"}"} button{"{"}font-size:1.1rem;padding:.4rem 1.2rem{"}"}</style></head>
            <body>
              <h1>FakePsp</h1>
              <p>{WebUtility.HtmlEncode(session.Description)}</p>
              <p><strong>{WebUtility.HtmlEncode(session.Currency)} {amount}</strong> to {WebUtility.HtmlEncode(session.MerchantAccount)}</p>
              {actions}
              {back}
            </body>
            </html>
            """;
    }
}
