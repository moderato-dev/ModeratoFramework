using Moderato.Testing.Integration;

var builder = WebApplication.CreateSlimBuilder(args);
builder.AddFakeOidcProvider(
    options => options.PersonasPath ??= Path.Combine(builder.Environment.ContentRootPath, "../../personas.json"));

var app = builder.Build();
app.MapFakeOidcProvider();
await app.RunAsync();
