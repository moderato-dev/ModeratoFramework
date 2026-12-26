namespace Moderato.EntityFrameworkCore.Files;

/// <summary>What happens to the files of an entity that is deleted.</summary>
public enum OwnerDeletion
{
    /// <summary>They are deleted with it.</summary>
    DeleteFiles,

    /// <summary>They stay, with their records, until the module removes them (<c>IFiles.RemoveAll</c>).</summary>
    KeepFiles,
}
