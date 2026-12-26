namespace Moderato.Files.EntityFrameworkCore;

/// <summary>The name of a module's files table, as the EF Core model
/// (<see cref="FilesModelBuilderExtensions.ApplyModeratoFiles"/>) maps it. The module's migration creates it
/// (<c>Moderato.Migrations</c>: <c>FileTableScripts.CreateV1(schema)</c>).</summary>
public static class FileTables
{
    /// <summary>The table of file records.</summary>
    public const string TableName = "Files";
}
