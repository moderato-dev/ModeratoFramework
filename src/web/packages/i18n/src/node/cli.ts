import { relative, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import {
  appBackendLocales,
  isUpToDate,
  resolveLocaleProject,
  writeMessageTypes,
} from './project.js';
import { validateLocales } from './validate.js';

const usage = `Usage: moderato-i18n <command> [options]

Commands:
  generate   Write typed keys + ICU parameters (messages.gen.ts) from the base language file
  check      Exit 1 when messages.gen.ts is out of date (CI)
  validate   Check every language against the base: keys, placeholders, ICU, metadata, and
             messages shared with the backend (a key of a module's Domain.Shared/locales) (CI)

Options:
  --cwd <dir>        Package root (default: current directory)
  --dir <dir>        Locale directory (default: src/locales)
  --base <lang>      Base language (default: base of the nearest languages.json, else en)
  --namespace <ns>   Namespace (default: package name without scope and "features-")
  --out <file>       Generated file (default: <dir>/messages.gen.ts)
  --sources <dir>    validate: report keys unused in this directory (default: src)
  --strict           validate: unused keys are errors`;

/** Returns the exit code. */
export function main(argv: string[]): number {
  const { positionals, values } = parseArgs({
    args: argv,
    allowPositionals: true,
    strict: false,
    options: {
      cwd: { type: 'string' },
      dir: { type: 'string' },
      base: { type: 'string' },
      namespace: { type: 'string' },
      out: { type: 'string' },
      sources: { type: 'string' },
      strict: { type: 'boolean' },
    },
  });
  const text = (v: unknown): string | undefined => (typeof v === 'string' ? v : undefined);
  const command = positionals[0];
  const cwd = text(values.cwd) ?? process.cwd();
  const options = {
    cwd,
    ...(text(values.dir) && { dir: text(values.dir) }),
    ...(text(values.base) && { baseLanguage: text(values.base) }),
    ...(text(values.namespace) && { namespace: text(values.namespace) }),
    ...(text(values.out) && { out: text(values.out) }),
  };
  try {
    switch (command) {
      case 'generate': {
        const project = resolveLocaleProject(options);
        const changed = writeMessageTypes(project);
        console.log(`${relative(cwd, project.out)} ${changed ? 'written' : 'up to date'}`);
        return 0;
      }
      case 'check': {
        const project = resolveLocaleProject(options);
        if (isUpToDate(project)) {
          return 0;
        }
        console.error(`${relative(cwd, project.out)} is out of date. Run: moderato-i18n generate`);
        return 1;
      }
      case 'validate': {
        const project = resolveLocaleProject(options);
        const sources = resolveLocaleProject({
          ...options,
          dir: text(values.sources) ?? 'src',
        }).dir;
        const { errors, warnings } = validateLocales({
          dir: project.dir,
          baseLanguage: project.baseLanguage,
          sources,
          shared: appBackendLocales(resolve(cwd)),
        });
        const strict = values.strict === true;
        for (const w of warnings) {
          (strict ? console.error : console.warn)(`${w.file}: ${w.message}`);
        }
        for (const e of errors) {
          console.error(`${e.file}: ${e.message}`);
        }
        const failed = errors.length > 0 || (strict && warnings.length > 0);
        if (!failed) {
          console.log(`Locales valid (${relative(cwd, project.dir) || '.'})`);
        }
        return failed ? 1 : 0;
      }
      default:
        console.error(usage);
        return 2;
    }
  } catch (e) {
    console.error(e instanceof Error ? e.message : String(e));
    return 1;
  }
}
