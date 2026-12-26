using System.Collections.Immutable;
using Moderato.Localization.MessageFormat;

namespace Moderato.Localization.Generators;

internal static class MessagesBuilder
{
    public static MessagesResult Build(
        ImmutableArray<ErrorModel> foundErrors,
        ImmutableArray<LocaleFileModel> foundFiles,
        string baseLanguage,
        string assemblyName,
        bool hasDomainError)
    {
        var errors = foundErrors
            .GroupBy(error => error.FullyQualifiedName, StringComparer.Ordinal)
            .Select(group => group.First())
            .OrderBy(error => error.FullyQualifiedName, StringComparer.Ordinal)
            .ToList();
        var files = foundFiles.OrderBy(file => file.Path, StringComparer.Ordinal).ToList();
        if (errors.Count == 0 && files.Count == 0)
        {
            return new MessagesResult(null, EquatableArray<DiagnosticInfo>.Empty);
        }

        var diagnostics = new List<DiagnosticInfo>();
        foreach (var file in files)
        {
            diagnostics.AddRange(file.Diagnostics);
        }

        var languages = MergeLanguages(files, diagnostics);
        languages.TryGetValue(baseLanguage, out var baseEntries);
        if (files.Count > 0 && baseEntries is null)
        {
            diagnostics.Add(
                DiagnosticInfo.Create(
                    LocalizationDiagnostics.MissingBaseFile,
                    new LocationInfo(files[0].Path, default, default),
                    baseLanguage));
        }
        else
        {
            CheckErrors(errors, baseEntries ?? [], baseLanguage, diagnostics);
            CheckTranslations(languages, baseEntries ?? [], baseLanguage, diagnostics);
            CheckFormats(errors, languages, baseEntries ?? [], diagnostics);
        }

        CheckCodes(errors, diagnostics);
        var (@namespace, className) = Names.ForAssembly(assemblyName);
        var keys = Names
            .KeyIdentifiers(
                (baseEntries?.Keys ?? Enumerable.Empty<string>()).Concat(
                    errors.Select(error => error.Code).OfType<string>()).Distinct(StringComparer.Ordinal))
            .Select(
                key => new KeyModel(
                    key.Identifier,
                    key.Key,
                    baseEntries is not null && baseEntries.TryGetValue(key.Key, out var entry) ? entry.Pattern : null));
        var readable = errors
            .Where(error => error.IsReadable)
            .OrderByDescending(error => error.Depth)
            .ThenBy(error => error.FullyQualifiedName, StringComparer.Ordinal);
        var model = new MessagesModel(
            @namespace,
            className,
            hasDomainError,
            new EquatableArray<KeyModel>(keys),
            new EquatableArray<ErrorModel>(readable));
        return new MessagesResult(model, new EquatableArray<DiagnosticInfo>(diagnostics));
    }

    private static Dictionary<string, Dictionary<string, LocaleEntry>> MergeLanguages(
        List<LocaleFileModel> files,
        List<DiagnosticInfo> diagnostics)
    {
        var languages = new Dictionary<string, Dictionary<string, LocaleEntry>>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in files)
        {
            if (!languages.TryGetValue(file.Language, out var entries))
            {
                entries = new Dictionary<string, LocaleEntry>(StringComparer.Ordinal);
                languages.Add(file.Language, entries);
            }

            foreach (var entry in file.Entries)
            {
                if (entries.TryGetValue(entry.Key, out var first))
                {
                    diagnostics.Add(
                        DiagnosticInfo.Create(
                            LocalizationDiagnostics.DuplicateKey,
                            entry.KeyLocation,
                            entry.Key,
                            file.Language,
                            first.KeyLocation.FilePath));
                    continue;
                }

                entries.Add(entry.Key, entry);
            }
        }

        return languages;
    }

    private static void CheckErrors(
        List<ErrorModel> errors,
        Dictionary<string, LocaleEntry> baseEntries,
        string baseLanguage,
        List<DiagnosticInfo> diagnostics)
    {
        foreach (var error in errors)
        {
            if (error.Code is null)
            {
                continue;
            }

            if (!baseEntries.TryGetValue(error.Code, out var entry))
            {
                diagnostics.Add(
                    DiagnosticInfo.Create(
                        LocalizationDiagnostics.MissingKey,
                        error.CodeLocation,
                        error.Name,
                        error.Code,
                        baseLanguage));
                continue;
            }

            if (!entry.IsValid)
            {
                continue;
            }

            var parameters = new HashSet<string>(
                error.Parameters.Select(parameter => parameter.Placeholder),
                StringComparer.Ordinal);
            var list = parameters.Count == 0
                ? "none"
                : string.Join(", ", parameters.OrderBy(name => name, StringComparer.Ordinal));
            foreach (var placeholder in FirstUses(entry).Where(placeholder => !parameters.Contains(placeholder.Name)))
            {
                diagnostics.Add(
                    DiagnosticInfo.Create(
                        LocalizationDiagnostics.UnknownErrorPlaceholder,
                        placeholder.Location,
                        error.Code,
                        placeholder.Name,
                        error.Name,
                        list));
            }

            var used = new HashSet<string>(
                entry.Placeholders.Select(placeholder => placeholder.Name),
                StringComparer.Ordinal);
            foreach (var parameter in error.Parameters.Where(parameter => !used.Contains(parameter.Placeholder)))
            {
                diagnostics.Add(
                    DiagnosticInfo.Create(
                        LocalizationDiagnostics.UnusedErrorParameter,
                        error.CodeLocation,
                        parameter.PropertyName,
                        error.Name,
                        error.Code,
                        baseLanguage));
            }
        }
    }

    private static void CheckTranslations(
        Dictionary<string, Dictionary<string, LocaleEntry>> languages,
        Dictionary<string, LocaleEntry> baseEntries,
        string baseLanguage,
        List<DiagnosticInfo> diagnostics)
    {
        foreach (var language in languages.OrderBy(language => language.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (string.Equals(language.Key, baseLanguage, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            foreach (var entry in language.Value.Values)
            {
                if (!baseEntries.TryGetValue(entry.Key, out var baseEntry))
                {
                    diagnostics.Add(
                        DiagnosticInfo.Create(
                            LocalizationDiagnostics.ExtraKey,
                            entry.KeyLocation,
                            entry.Key,
                            language.Key,
                            baseLanguage));
                    continue;
                }

                if (!entry.IsValid || !baseEntry.IsValid)
                {
                    continue;
                }

                var known = new HashSet<string>(
                    baseEntry.Placeholders.Select(placeholder => placeholder.Name),
                    StringComparer.Ordinal);
                foreach (var placeholder in FirstUses(entry).Where(placeholder => !known.Contains(placeholder.Name)))
                {
                    diagnostics.Add(
                        DiagnosticInfo.Create(
                            LocalizationDiagnostics.UnknownTranslationPlaceholder,
                            placeholder.Location,
                            entry.Key,
                            language.Key,
                            placeholder.Name,
                            baseLanguage));
                }
            }

            if (language.Key.IndexOf('-') >= 0)
            {
                continue;
            }

            foreach (var baseEntry in baseEntries.Values.Where(baseEntry => !language.Value.ContainsKey(baseEntry.Key)))
            {
                diagnostics.Add(
                    DiagnosticInfo.Create(
                        LocalizationDiagnostics.MissingTranslation,
                        baseEntry.KeyLocation,
                        baseEntry.Key,
                        language.Key,
                        baseLanguage));
            }
        }
    }

    // A bare {n} is grouped here and not by FormatJS (ADR-0045). The type comes from the error's property, else from
    // another use of the placeholder in the message or its base message.
    private static void CheckFormats(
        List<ErrorModel> errors,
        Dictionary<string, Dictionary<string, LocaleEntry>> languages,
        Dictionary<string, LocaleEntry> baseEntries,
        List<DiagnosticInfo> diagnostics)
    {
        var parametersByCode = errors
            .Where(error => error.Code is not null)
            .GroupBy(error => error.Code!, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First().Parameters, StringComparer.Ordinal);
        foreach (var language in languages.OrderBy(language => language.Key, StringComparer.OrdinalIgnoreCase))
        {
            foreach (var entry in language.Value.Values)
            {
                var bare = entry.Placeholders.Where(placeholder => placeholder.Type == IcuArgumentType.Simple).ToList();
                if (bare.Count == 0)
                {
                    continue;
                }

                var formats = new Dictionary<string, IcuArgumentType>(StringComparer.Ordinal);
                if (parametersByCode.TryGetValue(entry.Key, out var parameters))
                {
                    AddFormats(formats, parameters.Select(parameter => (parameter.Placeholder, parameter.Format)));
                }

                if (baseEntries.TryGetValue(entry.Key, out var baseEntry))
                {
                    AddFormats(formats, baseEntry.Placeholders.Select(use => (use.Name, use.Type)));
                }

                AddFormats(formats, entry.Placeholders.Select(use => (use.Name, use.Type)));
                foreach (var placeholder in bare)
                {
                    if (formats.TryGetValue(placeholder.Name, out var format))
                    {
                        diagnostics.Add(
                            DiagnosticInfo.Create(
                                LocalizationDiagnostics.UnformattedPlaceholder,
                                placeholder.Location,
                                entry.Key,
                                language.Key,
                                placeholder.Name,
                                FormatName(format)));
                    }
                }
            }
        }
    }

    private static void AddFormats(
        Dictionary<string, IcuArgumentType> formats,
        IEnumerable<(string Name, IcuArgumentType? Format)> uses)
    {
        foreach (var (name, format) in uses)
        {
            if (format is { } known && known != IcuArgumentType.Simple && !formats.ContainsKey(name))
            {
                formats.Add(name, known);
            }
        }
    }

    private static string FormatName(IcuArgumentType format) => format switch
    {
        IcuArgumentType.Date => "date",
        IcuArgumentType.Time => "time",
        _ => "number",
    };

    private static IEnumerable<PlaceholderInfo> FirstUses(LocaleEntry entry) =>
        entry.Placeholders.GroupBy(placeholder => placeholder.Name, StringComparer.Ordinal).Select(uses => uses.First());

    private static void CheckCodes(List<ErrorModel> errors, List<DiagnosticInfo> diagnostics)
    {
        foreach (var error in errors.Where(error => !error.IsCodeConstant))
        {
            diagnostics.Add(
                DiagnosticInfo.Create(LocalizationDiagnostics.NonConstantCode, error.CodeLocation, error.Name));
        }

        foreach (var group in errors.Where(error => error.Code is not null).GroupBy(
            error => error.Code!,
            StringComparer.Ordinal))
        {
            var first = group.First();
            foreach (var duplicate in group.Skip(1))
            {
                diagnostics.Add(
                    DiagnosticInfo.Create(
                        LocalizationDiagnostics.DuplicateCode,
                        duplicate.CodeLocation,
                        first.Name,
                        duplicate.Name,
                        group.Key));
            }
        }
    }
}
