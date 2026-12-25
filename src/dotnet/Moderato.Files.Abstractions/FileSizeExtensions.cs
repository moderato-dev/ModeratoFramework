namespace Moderato.Files.Abstractions;

/// <summary>File sizes that read as text: <c>10.Megabytes</c>.</summary>
public static class FileSizeExtensions
{
    extension(int count)
    {
        /// <summary>This many kilobytes (1024 bytes), in bytes.</summary>
        public long Kilobytes => count * 1024L;

        /// <summary>This many megabytes (1024 kilobytes), in bytes.</summary>
        public long Megabytes => count * 1024L * 1024L;

        /// <summary>This many gigabytes (1024 megabytes), in bytes.</summary>
        public long Gigabytes => count * 1024L * 1024L * 1024L;
    }
}
