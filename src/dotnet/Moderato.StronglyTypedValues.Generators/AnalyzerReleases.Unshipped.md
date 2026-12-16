; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
MODID001 | Moderato.StronglyTypedValues | Error | ID must be partial
MODID002 | Moderato.StronglyTypedValues | Error | ID must be a readonly record struct
MODID003 | Moderato.StronglyTypedValues | Error | Unsupported underlying type
MODID004 | Moderato.StronglyTypedValues | Error | ID must have exactly one property, the positional Value
MODID005 | Moderato.StronglyTypedValues | Error | ID must be a top-level, non-generic, non-file-local type
MODID006 | Moderato.StronglyTypedValues | Error | Guid ID must state a defined GuidKind
MODID007 | Moderato.StronglyTypedValues | Error | GuidKind only applies to a Guid ID
MODID008 | Moderato.StronglyTypedValues | Error | An ID owned elsewhere takes no GuidKind
