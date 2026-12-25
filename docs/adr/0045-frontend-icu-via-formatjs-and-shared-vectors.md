# ADR-0045: ICU via FormatJS in the frontend, vectors shared with the backend

Accepted · frontend · 2026-12-17 (owner, with the clarification on errors and shared forms)

## Context
- ADR-0009/0027 had `@moderato-dev/i18n` carry its own ICU parser, formatter and plural rules (a port of the backend's subset); we should not maintain ICU (#42).
- The backend's formatter (`Moderato.Localization`) is also hand-written; its parser is linked into the source generator (build-time checks MODL001-MODL012 with positions).
- .NET libraries evaluated (2026-12-17):
  - `MessageFormat` (jeffijoe/messageformat.net) 8.0.0: MIT, one maintainer, last release 2026-02, net8/net10/netstandard2.0 (runs on .NET 11); plural, select, selectordinal, number (integer, currency, percent), date (short, full), time (short, medium), custom formatters. Gaps: `#` is the raw `double` in the current thread culture (no grouping; a custom formatter cannot change it), unselected branches and unknown types are not validated, no AST or positions for the generator, a missing argument throws.
  - `ICU4N` 60.1.0-alpha: the real ICU (MessageFormat, MessagePattern), Apache-2.0, but alpha since 2017, ICU 60 / CLDR 32 data, about 9 MB plus J2N.
  - .NET itself has no MessageFormat API.

## Decision
- `@moderato-dev/i18n` formats with FormatJS `intl-messageformat` and parses (generator, validator) with `@formatjs/icu-messageformat-parser`; tags are literal text (`ignoreTag`).
- Date and time styles are configured to the backend's (.NET `d`, `D`, `t`, `T`); the time zone applies to every date and time argument.
- `select` keys are camelCase (FormatJS rejects `-`): the generator maps enum members `TooLong` → `tooLong`, the backend parser rejects `-`.
- Frontend-only messages may use full ICU (number and date skeletons); messages shared with the backend stay in the backend's subset.
- User-facing errors are formatted in the frontend from ProblemDetails `messageKey` + parameters (ADR-0009); the backend subset formats only emails, PDFs and the fallback `detail`.
- The validator forbids, in shared messages, forms that behave differently on the two sides (e.g. a bare `{n}` for a number: write `{n, number}`): MODL013 and MODL014 in backend files, `moderato-i18n validate` for a frontend message whose key a module's `Domain.Shared/locales` also has (#150).
- The backend keeps its hand-written ICU subset (`Moderato.Localization`); no .NET library fits (Rejected), and the shared vectors guard it (lead's decision on #42).
- One set of vectors, `tests/Shared/LocalizationContract/icu-formatting.json`, runs in both test suites (`FormattingTheSharedCases`, `icu-formatting.test.ts`); a behaviour difference is either fixed or listed as known below.
- Known differences (not in the vectors): FormatJS leaves `{n}` with a number ungrouped and `{d}` with a date unformatted (use `{n, number}`, `{d, date}`; the generated types forbid a `Date` in `{d}`), returns a message with a missing argument unformatted, accepts a lone `}` (`parseIcu` rejects it), keeps `#` literal in a `select` nested in a `plural`, writes a plain space before AM/PM (.NET: narrow no-break space) and a no-break space in French percent (.NET: plain space).

## Rejected
|Alternative|Why|
|-|-|
|Keep the own frontend port|ICU maintained twice|
|i18next ICU plugin|Also FormatJS underneath, but no typed parameters and i18next-specific options|
|Backend: `MessageFormat` (jeffijoe/messageformat.net)|`#` ungrouped in the thread culture, no validation of unselected branches, no AST or positions for the generator|
|Backend: `ICU4N`|Alpha since 2017, ICU 60 / CLDR 32 data, about 9 MB|

## Consequences
- The frontend gains full ICU and CLDR plural rules for every language; FormatJS with its parser is about 16 kB gzip, minus the removed port.
- The backend formatter stays hand-written; the shared vectors keep both sides aligned, also on booleans (`true`, `false`).
