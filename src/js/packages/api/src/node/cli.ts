import { appendFileSync, existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join, relative, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import { changedFiles, generateClient, hasTaggedOperations, holdsStarter, writeClient } from './generate.js';

const usage = `Usage: moderato-api <generate|check> --input <openapi.json> --output <dir> [--tags <Tag,Tag>] [--fetch <module>] [--cwd <dir>]

  generate   Write one typed fetch function per operationId (orval) from the committed OpenAPI document (written by the .NET host build)
  check      Exit 1 when the folder differs from what generate would write (CI drift check)

  --output   The generated folder, e.g. src/api/generated (marked linguist-generated in .gitattributes)
  --tags     Keep only the operations with these tags (the host tags every operation with its module name) and the models they use
  --fetch    Module that exports apiFetch, as imported from the generated folder (e.g. ../../fetch.js); default the shell's instance`;

/** Marks the generated folder for GitHub's diff and language statistics. */
function ensureGitattributes(cwd: string, output: string): void {
  const line = `${relative(cwd, output).replace(/\\/g, '/')}/** linguist-generated`;
  const file = join(cwd, '.gitattributes');
  const current = existsSync(file) ? readFileSync(file, 'utf8') : '';
  if (current.split(/\r?\n/).includes(line)) return;
  if (current === '') writeFileSync(file, `${line}\n`);
  else appendFileSync(file, `${current.endsWith('\n') ? '' : '\n'}${line}\n`);
}

/** CI is on for any value but empty, `false` or `0` (case-insensitive). */
const isCi = (): boolean => !['', 'false', '0'].includes((process.env.CI ?? '').trim().toLowerCase());

/** Returns the exit code. */
export async function main(argv: string[]): Promise<number> {
  const { positionals, values } = parseArgs({
    args: argv,
    allowPositionals: true,
    strict: false,
    options: {
      input: { type: 'string' },
      output: { type: 'string' },
      tags: { type: 'string', multiple: true },
      fetch: { type: 'string' },
      cwd: { type: 'string' },
    },
  });
  const command = positionals[0];
  const cwd = typeof values.cwd === 'string' ? values.cwd : process.cwd();
  if (
    (command !== 'generate' && command !== 'check') ||
    typeof values.input !== 'string' ||
    typeof values.output !== 'string'
  ) {
    console.error(usage);
    return 2;
  }
  const input = resolve(cwd, values.input);
  const output = resolve(cwd, values.output);
  const tags = (values.tags ?? []).flatMap((t) => String(t).split(',')).filter(Boolean);
  try {
    const document = JSON.parse(readFileSync(input, 'utf8')) as Record<string, unknown>;
    if (tags.length && !hasTaggedOperations(document, tags)) {
      const missing = `no operation tagged ${tags.join(', ')} in ${relative(cwd, input)}: build the host first (the tag is the module name).`;
      if (command === 'check' && holdsStarter(output)) {
        // A misspelled module must not stay green: CI has no excuse, the host is built there.
        if (isCi()) {
          console.error(`${relative(cwd, output)} still holds the starter client: ${missing}`);
          return 1;
        }
        console.warn(`${relative(cwd, output)} holds the starter client: ${missing}`);
        return 0;
      }
      console.error(missing);
      return 1;
    }
    const files = await generateClient(document, {
      tags,
      cwd,
      ...(typeof values.fetch === 'string' ? { fetch: values.fetch } : {}),
    });
    const changed = changedFiles(output, files);
    const shown = relative(cwd, output).replace(/\\/g, '/');
    if (command === 'check') {
      if (!changed.length) return 0;
      console.error(
        `${shown} is out of date with ${relative(cwd, input)} (${changed.slice(0, 5).join(', ')}${changed.length > 5 ? ', ...' : ''}). Run: moderato-api generate`,
      );
      return 1;
    }
    if (changed.length) writeClient(output, files);
    ensureGitattributes(cwd, output);
    console.log(`${shown} ${changed.length ? 'written' : 'up to date'}`);
    return 0;
  } catch (e) {
    console.error(e instanceof Error ? e.message : String(e));
    return 1;
  }
}
