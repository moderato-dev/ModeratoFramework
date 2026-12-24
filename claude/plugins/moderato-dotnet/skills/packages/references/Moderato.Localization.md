# Moderato.Localization

`IStringLocalizer` over JSON locale files with ICU MessageFormat, embedded per module assembly and registered explicitly; translates a `DomainError` (key = code, typed parameters) without reflection.

## Install
1. `<PackageReference Include="Moderato.Localization" />` (or via `Moderato.Layer.Application`)
2. Per module, its own resources (no assembly scanning). `BankingMessages` is generated in `Banking.Domain.Shared` by [Moderato.Localization.Generators](Moderato.Localization.Generators.md), which also embeds `locales/*.json`:

```csharp
services.AddModeratoLocalization(o => o.AddResources(BankingMessages.Assembly, BankingMessages.GetParameters));
```

## Use
```csharp
// Any text: CurrentUICulture; one dictionary = named placeholders, otherwise numbered ({0}, {1})
LocalizedString text = localizer[BankingMessages.Keys.AccountsMaxReached,
    new Dictionary<string, object?> { ["maximum"] = 5, ["actual"] = 6 }];

// A domain error (ProblemDetails, logging): DomainErrorLocalizer
LocalizedDomainError localized = errors.Localize(new AccountErrors.MaxReached(Actual: 6, Maximum: 5), CultureInfo.GetCultureInfo("nl"));
// Detail "Maximaal 5 rekeningen; u hebt er 6."   Code = MessageKey = "accounts.max-reached"
// Parameters { ["actual"] = 6, ["maximum"] = 5 }  IsResourceNotFound false
```

ProblemDetails: `DomainError.From(error)` (unions) → `Localize(...)` → `code`, `messageKey`, `parameters`, `detail`; culture = `CurrentUICulture` (request culture).

## Registered
|Service|Lifetime|Notes|
|-|-|-|
|`JsonStringLocalizerFactory`, `IStringLocalizerFactory`|singleton|one instance; do not combine with resx `AddLocalization()`|
|`IStringLocalizer<T>`|transient|`StringLocalizer<T>`; every `T` sees every key|
|`DomainErrorLocalizer`|singleton|`Localize(DomainError, CultureInfo? = null)`|

Calling `AddModeratoLocalization` again (one call per module) adds resources; services are registered once.

## Lookup
- One global key space (`area.code`) over all registered assemblies, read at first use.
- Same key twice among the framework packages and the modules, in any combination (same language): `InvalidOperationException` at first use. Framework texts (`concurrency.conflict`, `concurrency.stale-version` in en/nl/fr/de, and those of ETags, Files, Idempotency, MultiTenancy) are reworded only in the overlay, which overrides everything.
- Culture chain: `nl-BE` → `nl` → `BaseLanguage`. Numbers and dates use the requested culture (`nl-BE`), also when the text comes from `nl`.
- Missing key: value = key, `ResourceNotFound = true`, warning logged once per key.
- Invalid ICU (only possible via the overlay): text shown unformatted, warning logged once.
- `GetAllStrings`: raw ICU patterns of the culture (with parents: closest language wins); `@key` metadata is never a translation.
- Embedded resource names: `…locales/<language>.json` (package props) or `….locales.<language>.json` (SDK default).

## ICU subset
Same parser at build time (generator) and runtime: everything outside this table is a build error (MODL005). Hand-written: no .NET library fits yet (ADR-0045); `tests/Shared/LocalizationContract/icu-formatting.json` holds the vectors `@moderato-dev/i18n` (FormatJS) formats identically.

|Syntax|Output|
|-|-|
|`{name}`|numbers as `{name, number}`; `DateTime(Offset)` as `g`; otherwise `IFormattable` in the culture|
|`{n, number}` · `{n, number, integer}` · `{n, number, percent}`|`#,##0.###` · `#,##0` · `P0`|
|`{d, date}` · `short` · `medium` · `long` · `full`|`d` (default, short, medium) · `D` (long, full); `DateTime(Offset)`, `DateOnly`|
|`{d, time}` · `short` · `medium` · `long` · `full`|`t` (short) · `T` (default, others); `DateTime(Offset)`, `TimeOnly`|
|`{n, plural, offset:1 =0 {…} one {…} other {…}}`|exact `=N` on n first, then the category of n − offset; `#` = n − offset|
|`{n, selectordinal, one {#st} two {#nd} few {#rd} other {#th}}`|ordinal categories|
|`{x, select, empty {…} tooLong {…} other {…}}`|string as is; enum camelCase (`TooLong` → `tooLong`; FormatJS rejects `-` in keys); bool `true`/`false`|
|nesting|any mix, depth ≤ 32; `#` = closest plural, also inside a nested `select` (FormatJS: literal `#`)|
|`''` · `'{literal}'` · `'#'`|apostrophe · quoted syntax characters (ICU `DOUBLE_OPTIONAL`); other `'` literal|

- `other` is required in `plural`, `selectordinal` and `select`; selectors: `zero one two few many other =N`.
- Not supported: `choice`, `spellout`, `ordinal`, `duration`, number/date skeletons and patterns (`::…`, `yyyy`).
- Cardinal: en, nl, de (and unknown languages) `one` = integer 1 without decimals; fr `one` = 0 ≤ n < 2, `many` = non-zero multiple of 1 000 000. Ordinal: en one/two/few; fr `one` = 1; nl, de `other` only.
- Missing argument: shown as `{name}`; `plural`/`select` take `other`. `null`: empty text.
- Parsing is culture-invariant (ordinal keys, invariant numbers); a message is parsed once and cached.

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`AddResources(assembly, errorParameters?)`|—|Locale files of the assembly; optional generated parameter reader. Repeats are ignored.|
|`AddFrameworkResources(assembly, errorParameters?)`|—|For Moderato packages: locale files loaded as framework texts (packages call it; apps do not)|
|`BaseLanguage`|`en`|Last fallback; same value as `ModeratoBaseLanguage` of the projects with locale files|
|`OverlayDirectory`|none|`<language>.json` files (`nl.json`, `nl-BE.json`, …) that override or add keys; read once at first use; a missing directory is ignored|

## Rules
- [Localization](../../../../moderato-engineering/skills/localization/SKILL.md) (ADR-0009)
- [Results and errors](../../dotnet-backend/references/results-and-errors.md) (ProblemDetails fields)
- Never store translated text (audit, errors): store keys + typed parameters, translate when shown.
