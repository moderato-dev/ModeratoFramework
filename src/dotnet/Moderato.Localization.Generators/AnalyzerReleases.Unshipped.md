; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
MODL001 | Moderato.Localization | Error | Domain error code is not a compile-time constant
MODL002 | Moderato.Localization | Error | Domain error code has no key in the base-language file
MODL003 | Moderato.Localization | Error | Message uses a placeholder the domain error does not have
MODL004 | Moderato.Localization | Info | Domain error parameter is not used in its message
MODL005 | Moderato.Localization | Error | Invalid ICU message
MODL006 | Moderato.Localization | Error | Translation key is not in the base-language file
MODL007 | Moderato.Localization | Warning | Key has no translation
MODL008 | Moderato.Localization | Error | Translation uses a placeholder the base message does not have
MODL009 | Moderato.Localization | Error | Duplicate key
MODL010 | Moderato.Localization | Error | Locale file is not a flat JSON object of strings
MODL011 | Moderato.Localization | Error | Two domain errors use the same code
MODL012 | Moderato.Localization | Error | No base-language locale file
MODL013 | Moderato.Localization | Error | Number or date in a message without its format
MODL014 | Moderato.Localization | Error | '#' in a select inside a plural
