using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Mcp;
using Moderato.Modularity;
using Moderato.Results;

namespace Moderato.Testing.Integration.Mcp.Tests;

internal sealed class NotesModule : IModule, IModuleWithMcp
{
    public const string Read = "notes.read";
    public const string Write = "notes.write";

    public string Name => "notes";

    public static Task<ModuleHost> StartAsync() => ModuleHostBuilder.For<NotesModule>()
        .WithoutMultiTenancy()
        .WithMcp(mcp => mcp.WithoutAudit("notes"))
        .StartAsync(TestContext.Current.CancellationToken);

    public void Install(IServiceCollection services, IConfiguration configuration) =>
        services.AddPermissions(Read, Write);

    public void AddMcp(McpModuleBuilder mcp) => mcp.AddTools<NoteTools>();
}

public sealed record Note(int Id, string Text);

public sealed record NoteUnknown() : NotFoundError("notes.unknown");

public sealed record NoteTooLong() : InvalidError("notes.too-long");

[McpServerToolType]
public sealed class NoteTools
{
    [McpServerTool, Description("Reads one note.")]
    [Authorize(Policy = NotesModule.Read)]
    public static Result<Note, NoteUnknown> GetNote(int noteId) =>
        noteId == 1 ? new Note(1, "Café") : new NoteUnknown();

    [McpServerTool, Description("Writes a note.")]
    [Authorize(Policy = NotesModule.Write)]
    public static Result<Note, NoteTooLong> WriteNote([MaxLength(50)] string text) =>
        text.Length > 10
            ? new NoteTooLong()
            : new Note(2, text);
}
