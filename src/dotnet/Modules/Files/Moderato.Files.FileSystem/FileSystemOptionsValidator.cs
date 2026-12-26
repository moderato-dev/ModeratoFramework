using Microsoft.Extensions.Options;

namespace Moderato.Files.FileSystem;

internal sealed class FileSystemOptionsValidator : IValidateOptions<FileSystemOptions>
{
    public ValidateOptionsResult Validate(string? name, FileSystemOptions options) =>
        string.IsNullOrWhiteSpace(options.RootPath)
            ? ValidateOptionsResult.Fail(
                $"{FileSystemOptions.SectionName}{(string.IsNullOrEmpty(name) ? "" : $":Accounts:{name}")}:"
                + $"{nameof(FileSystemOptions.RootPath)} is not set; name the directory that holds the containers.")
            : ValidateOptionsResult.Success;
}
