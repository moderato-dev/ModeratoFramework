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
MODVO001 | Moderato.StronglyTypedValues | Error | Value object must be partial
MODVO002 | Moderato.StronglyTypedValues | Error | Value object must be a readonly record struct
MODVO003 | Moderato.StronglyTypedValues | Error | Unsupported underlying type
MODVO004 | Moderato.StronglyTypedValues | Error | The generator owns the constructor and Value
MODVO005 | Moderato.StronglyTypedValues | Error | Value object must be a top-level, non-generic, non-file-local type
MODVO006 | Moderato.StronglyTypedValues | Error | Value object needs Validate returning a domain error
MODVO007 | Moderato.StronglyTypedValues | Info | Validate returns an error that is not an InvalidError
MODVO008 | Moderato.StronglyTypedValues | Error | Normalize has the wrong signature
MODID009 | Moderato.StronglyTypedValues | Error | Owner must name a module or system
