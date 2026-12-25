using FakePsp;
using Moderato.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);
builder.AddModeratoSharedSecret(WebhookSettings.WebhookSecretKey);
builder.Services.AddOptions<FakePspSettings>().BindConfiguration(FakePspSettings.Section).ValidateOnStart();
builder.Services.AddOptions<WebhookSettings>().BindConfiguration(WebhookSettings.Section).ValidateOnStart();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<Sessions>();
builder.Services.AddHttpClient<Webhooks>();
builder.Services.AddHealthChecks();

var app = builder.Build();
app.MapHealthChecks("/health");

// The merchant (the app): open, cancel, refund. Opening and refunding are idempotent by the Idempotency-Key header.
app.MapPost("/sessions", (SessionRequest request, HttpContext context, Sessions sessions) =>
{
    var key = context.Request.Headers["Idempotency-Key"].ToString();
    if (key.Length == 0)
        return Results.Problem("Idempotency-Key is required.", statusCode: StatusCodes.Status400BadRequest);

    if (request.ReturnUrl is { } returnUrl
        && !(returnUrl.IsAbsoluteUri && returnUrl.Scheme is ("http" or "https")))
        return Results.Problem("returnUrl is an absolute http(s) URL.", statusCode: StatusCodes.Status400BadRequest);

    var session = sessions.Open(key, () => new CheckoutSession(
        $"sess_{Guid.NewGuid():N}",
        request.Reference,
        request.MerchantAccount,
        request.AmountInCents,
        request.Currency,
        request.Description ?? "Payment",
        request.ReturnUrl));
    var url = new Uri($"{context.Request.Scheme}://{context.Request.Host}/sessions/{session.Id}");
    return Results.Created(url, new SessionResponse(session.Id, url));
});

app.MapPost("/sessions/{id}/cancel", (string id, Sessions sessions) => sessions.Find(id) switch
{
    null => Results.NotFound(),
    { Status: "paid" or "refunded" } => Results.Conflict(),
    var session => Cancel(session),
});

app.MapPost("/sessions/{id}/refunds", (string id, RefundRequest request, Sessions sessions) =>
{
    var session = sessions.Find(id);
    if (session is null)
        return Results.NotFound();

    lock (session)
    {
        if (session.Status is not ("paid" or "refunded") || request.AmountInCents != session.AmountInCents)
            return Results.Conflict();

        session.Status = "refunded";
        session.RefundId ??= $"re_{Guid.NewGuid():N}";
        return Results.Ok(new RefundResponse(session.RefundId));
    }
});

// The buyer: the page, and its two buttons. The webhook goes out after the answer (with its one retry).
app.MapGet("/sessions/{id}", (string id, Sessions sessions) =>
    sessions.Find(id) is { } session ? Results.Content(PaymentPage.Render(session), "text/html") : Results.NotFound());

app.MapPost("/sessions/{id}/pay", (
    string id,
    Sessions sessions,
    Webhooks webhooks,
    IHostApplicationLifetime lifetime) =>
    Complete(id, "paid", "session.paid", null, sessions, webhooks, lifetime));

app.MapPost("/sessions/{id}/decline", (
    string id,
    Sessions sessions,
    Webhooks webhooks,
    IHostApplicationLifetime lifetime) =>
    Complete(id, "declined", "session.declined", "card-declined", sessions, webhooks, lifetime));

await app.RunAsync();

static IResult Cancel(CheckoutSession session)
{
    lock (session)
    {
        if (session.Status == "open")
            session.Status = "cancelled";
    }

    return Results.Ok();
}

static IResult Complete(
    string id,
    string status,
    string type,
    string? reason,
    Sessions sessions,
    Webhooks webhooks,
    IHostApplicationLifetime lifetime)
{
    var session = sessions.Find(id);
    if (session is null)
        return Results.NotFound();

    lock (session)
    {
        if (session.Status != "open")
            return Results.Redirect($"/sessions/{id}");

        session.Status = status;
    }

    _ = Task.Run(
        () => webhooks.SendAsync(session, type, reason, lifetime.ApplicationStopping),
        lifetime.ApplicationStopping);
    return Results.Redirect(session.ReturnUrl?.AbsoluteUri ?? $"/sessions/{id}");
}
