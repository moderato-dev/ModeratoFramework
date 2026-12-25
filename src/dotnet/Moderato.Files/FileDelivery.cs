namespace Moderato.Files;

/// <summary>How the files of a container reach the browser. The host chooses, there is no default.</summary>
public enum FileDelivery
{
    /// <summary>The app streams the content. Needed for storage in a private network.</summary>
    Stream,

    /// <summary>The app redirects to a short-lived storage link. Not possible with the file system.</summary>
    Redirect,
}
