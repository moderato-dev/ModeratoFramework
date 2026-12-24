---
name: localization
description: Applies Moderato localization conventions shared by backend and frontend - JSON with ICU MessageFormat, typed keys, code-defined contracts, validation of all languages. Use when adding or changing user-facing text, error messages, translation files or keys.
paths:
  - "**/locales/**/*.json"
---

# Localization (ADR-0009)

- JSON, flat keys, ICU; one file per module/feature per language; optional `@key` metadata (description, context, placeholder types).
- Owner defines the contract:
  - Backend: generator derives keys + typed placeholders from `DomainError` records and enums (a reason is an enum, translated with `select`); analyzer diagnostics `MODL001`-`MODL014` fail the build (warnings are errors) on a missing key, wrong placeholder, invalid ICU, unknown key in a translation, missing base file; a missing translation is MODL007. Base file: `<M>.Domain.Shared/locales/en.json`; ICU subset: `Moderato.Localization`.
  - Frontend-only: base file; `@moderato-dev/i18n` formats ICU with FormatJS (full ICU; i18next only carries namespaces, `parseInterpolation: false`; vectors shared with the backend: `tests/Shared/LocalizationContract`, ADR-0045), typed keys per package (`ResourceNamespaceMap`), a Vite step that emits typed ICU parameters, and a locale validator.
- Backend texts reach the frontend via the generated OpenAPI client.
- User-facing errors are formatted in the frontend from ProblemDetails `messageKey` + `parameters`; the backend formats only emails, PDFs and the fallback `detail` (ADR-0045).
- Shared messages (every backend message, and a frontend message with the same key) use only forms both sides format alike. Forbidden by the build (MODL005, MODL013, MODL014) and by `moderato-i18n validate`; frontend-only messages may use full ICU:
  - a number or date without its format: write `{n, number}`, `{d, date}`, `{t, time}`
  - a lone `}` (also frontend-only): write `'}'`
  - `#` directly in a `select` inside a `plural`: put the `plural` inside the `select`
- CI validates every language against the base: same keys, same placeholders, valid ICU, no extras; unused keys reported.

## Writing messages
- `plural`/`selectordinal` for counts, `select` for context, ICU number/date formats.
- Business terms as parameters are keys themselves; grammar via `select` on a term property.
- Same word, other context → own key + description.
- Never store translated text (audit, errors): keys + typed parameters.

## Languages
- Base per project; default English (shared modules too).
- App: one list, `languages.json` (`{ "base": "en", "extra": ["nl"] }`, ADR-0009); nothing else lists languages. Add a language: add it there, run `MODERATO_WRITE_LOCALES=1 dotnet test --project tests/<App>.ConventionTests` (writes every `locales/<language>.json` from the base, also in feature packages and their `i18n.ts`), then translate.
- Framework texts ship with their package: the shell's namespace `shell` (en, nl; dialogs, banner, errors, unsupported browser page). An app adds no keys for them; a language the shell lacks shows English until the package adds it. `<html lang>` follows the language; `<noscript>` has one line per app language.
- Baked into the build; optional external overlay at runtime.
