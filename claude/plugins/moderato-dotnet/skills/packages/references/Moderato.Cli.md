# Moderato.Cli

The start CLI: one command turns an empty repository into a Moderato app that builds. A .NET tool package (command `moderato`), run with the native `dnx` of .NET 10+.

## Install
Nothing to install: `dnx Moderato.Cli new <App>` (= `dotnet tool exec Moderato.Cli`) fetches the tool from the Moderato feed (ADR-0013). Its version is the framework version: it installs `Moderato.Templates` of the same version.

## Use
```bash
dnx Moderato.Cli new Ticketing                          # a person: asks for the missing values
dnx Moderato.Cli new Ticketing --yes --worker           # never asks: missing values take their defaults
dnx Moderato.Cli new --from app.json                    # an AI or CI: answers file, validated against the schema
dnx Moderato.Cli new Ticketing --yes --dry-run          # prints the answers (JSON, reusable as --from) and the plan
dnx Moderato.Cli schema                                 # the JSON Schema of every parameter
dnx Moderato.Cli help identity-provider                 # one parameter: values, default, when to ask
```

`new` runs these steps in order (`--dry-run` prints them; the first failing step stops the run):
1. `dotnet new install Moderato.Templates::<version>` (from `--local-feed` too, when given).
2. `dotnet new moderato-app` into `.moderato-new/` with the template parameters; the CLI never re-implements the template.
3. Moves the files into the app root; an existing `README*` or `LICENSE*` is kept.
4. `.claude/settings.json`: marketplace `github` `moderato-dev/ModeratoFramework` with `ref` `v<version>` (no ref for `0.0.0-dev`: the default branch), plugin `moderato@moderato` enabled; other settings kept.
5. Fills the `CLAUDE.md` choices table and description; an undecided answer keeps the `<...>` placeholder, so the AI working in the app asks later.
6. First build (skip: `--no-build`): `dotnet build <App>.slnx`, `pnpm install`, `pnpm api:generate`, `pnpm build`.

## Configure
|Setting|Default|Meaning|
|-|-|-|
|Parameters (`--worker`, `--hosting`, `--identity-provider`, `--time-zone`, `--tickets`, `--ticket-key`, `--description`, `--local-feed`, `--local-js`)|schema defaults|One home: `moderato-app.schema.json` in the tool (`moderato schema`, `moderato help <topic>`); `x-ask` says when to ask, `x-template-parameter` marks the ones passed to `dotnet new`|
|`--from <file.json>`|none|Answers file; flags override it; unknown properties and wrong values fail before anything runs|
|`--yes`|asks|Never ask. Also non-interactive: `--from`, `CI` or `TF_BUILD` set, input not a terminal. A missing name then fails instead of asking|
|`--output`, `-o`|current folder|App root. Empty = missing, or only `.git`, `README*`, `LICENSE*`; anything else needs `--force` (generated files replace existing ones)|
|`--dry-run`, `--no-build`|off|Plan only; skip the first build|

## Rules
- The schema mirrors the `moderato-app` parameters: `MirroringTheTemplateParameters` fails when `template.json` gains a parameter the schema lacks (only `moderatoVersion` is set by the CLI). New choices belong in the template first.
- Gate: `node scripts/cli-smoke.mjs` packs the tool and runs it through `dotnet tool exec` with an answers file in a fresh repository.
- Templates: [Moderato.Templates](Moderato.Templates.md).
