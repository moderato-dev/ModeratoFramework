; Unshipped analyzer release
; https://github.com/dotnet/roslyn-analyzers/blob/main/src/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
MODID001 | Moderato.Ids | Error | ID must be partial
MODID002 | Moderato.Ids | Error | ID must be a readonly record struct
MODID003 | Moderato.Ids | Error | Unsupported underlying type
MODID004 | Moderato.Ids | Error | ID must have exactly one property, the positional Value
MODID005 | Moderato.Ids | Error | ID must be a top-level, non-generic, non-file-local type
MODID006 | Moderato.Ids | Error | Guid ID must state a defined GuidKind
MODID007 | Moderato.Ids | Error | GuidKind only applies to a Guid ID
