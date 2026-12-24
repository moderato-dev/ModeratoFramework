using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.Contracts;
using Moderato.Testing.Integration.TestApp;

var builder = WebApplication.CreateBuilder(args);

// Read eagerly, like real hosts do: proves test settings arrive before Program reads its configuration.
var connectionString = builder.Configuration.GetConnectionString(TestAppSettings.ConnectionStringName) ?? string.Empty;

builder.Services.AddProblemDetails();
builder.Services.TryAddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IGreeter, Greeter>();

// An outbound client to a third party, as an integration adapter registers it.
builder.Services.AddHttpClient(
    TestAppSettings.PartnerClient,
    client => client.BaseAddress = new Uri("https://partner.example.com/"));

// A production-like default scheme: the test scheme has to take over the defaults.
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
builder.Services.AddAuthorization(options =>
    options.AddPolicy(
        TestAppSettings.ReadAccounts,
        policy => policy.RequireClaim("permission", TestAppSettings.ReadAccounts)));

var app = builder.Build();

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/settings/connection-string", () => connectionString);
app.MapGet(
    "/settings/connection-strings/{name}",
    (string name, IConfiguration configuration) => configuration.GetConnectionString(name) ?? string.Empty);
app.MapGet("/time", (TimeProvider time) => time.GetUtcNow());
app.MapGet("/greeting", (IGreeter greeter) => greeter.Greet());

app.MapGet("/me", (ClaimsPrincipal user) => new SignedInUser(
        user.FindFirstValue(ClaimTypes.NameIdentifier),
        user.Identity?.Name,
        user.FindFirstValue("tenant_id"),
        [.. user.FindAll("permission").Select(claim => claim.Value)],
        [.. user.FindAll(ClaimTypes.Role).Select(claim => claim.Value)],
        user.IsInRole("teller")))
   .RequireAuthorization();
app.MapGet("/accounts", () => "accounts").RequireAuthorization(TestAppSettings.ReadAccounts);

app.MapGet("/problems/rule", () => TypedResults.Problem(
    statusCode: StatusCodes.Status422UnprocessableEntity,
    detail: "A customer can have at most 5 accounts.",
    extensions: new Dictionary<string, object?>
    {
        ["code"] = "accounts.max-reached",
        ["parameters"] = new Dictionary<string, object?> { ["actual"] = 6, ["maximum"] = 5 },
    }));
app.MapPost("/problems/validation", () => TypedResults.ValidationProblem(
    new Dictionary<string, string[]> { ["Name"] = ["The Name field is required."] }));
app.MapGet("/problems/unexpected", string () => throw new InvalidOperationException("Sensitive internals"));

app.MapPost("/items", () => TypedResults.Created("/items/42", new Item(42, TestAppSettings.CurrentVersion)));
app.MapGet("/items/{id:int}", (int id, HttpContext context) =>
{
    if (context.Request.Headers.IfNoneMatch == TestAppSettings.CurrentETag)
        return Results.StatusCode(StatusCodes.Status304NotModified);

    context.Response.Headers.ETag = TestAppSettings.CurrentETag;
    return Results.Ok(new Item(id, TestAppSettings.CurrentVersion));
});
app.MapPut("/items/{id:int}", (int id, HttpContext context) =>
    context.Request.Headers.IfMatch.ToString() switch
    {
        "" => Results.Problem(statusCode: StatusCodes.Status428PreconditionRequired),
        TestAppSettings.CurrentETag => Results.NoContent(),
        _ => Results.Problem(statusCode: StatusCodes.Status412PreconditionFailed),
    });

app.MapPost("/echo", (HttpContext context) =>
    TypedResults.Stream(context.Request.Body, context.Request.ContentType?.Split(';')[0]));
app.MapPost("/orders", (HttpContext context) =>
    context.Request.Headers["Idempotency-Key"].ToString() is { Length: > 0 } key
        ? Results.Ok(key)
        : Results.Problem(statusCode: StatusCodes.Status400BadRequest));

app.MapMethods("/customers", ["QUERY"], ([FromBody] CustomerQuery query) =>
{
    var matching = TestAppSettings.Customers
        .Where(name => query.Search is null || name.Contains(query.Search, StringComparison.OrdinalIgnoreCase))
        .ToList();
    var page = matching.Skip((query.Page - 1) * query.PageSize).Take(query.PageSize).ToList();
    return PagedResult.Create(page, query, matching.Count);
});

app.MapGet("/db/greetings", async (CancellationToken cancellationToken) =>
{
    await using var connection = new SqlConnection(connectionString);
    await connection.OpenAsync(cancellationToken);
    await using var command = new SqlCommand("SELECT Text FROM dbo.Greetings ORDER BY Text", connection);
    await using var reader = await command.ExecuteReaderAsync(cancellationToken);
    var greetings = new List<string>();
    while (await reader.ReadAsync(cancellationToken))
        greetings.Add(reader.GetString(0));
    return greetings;
});

await app.RunAsync();
