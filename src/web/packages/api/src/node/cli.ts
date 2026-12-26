import { appendFileSync, existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join, relative, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import { generateClient } from './generate.js';
import { changedFiles, writeClient } from './generated-files.js';
import { moduleDocuments } from './module-documents.js';

const maxChangedShown = 5;

const usage = `Usage: moderato-api <generate|check> --input <openapi dir> --output <dir> [--fetch <module>] [--cwd <dir>]

  generate   Write the app's API client from the committed OpenAPI documents (written by the .NET host build): a folder per module
             with one typed fetch function per operationId (orval), query and mutation options and its own model/
  check      Exit 1 when the folder differs from what generate would write (CI drift check)

  --input    The host's openapi folder: each <module>.json; the combined <App>.Host.json is not read. Or one <module>.json
  --output   The generated folder, e.g. src (of the src/web/api package; marked linguist-generated in .gitattributes)
  --fetch    Module that exports apiFetch, as imported from the generated folder (e.g. ../../fetch.js); default the shell's instance`;

function ensureGitattributes(cwd: string, output: string): void {
  const line = `${relative(cwd, output).replace(/\\/g, '/')}/** linguist-generated`;
  const file = join(cwd, '.gitattributes');
  const current = existsSync(file) ? readFileSync(file, 'utf8') : '';
  if (current.split(/\r?\n/).includes(line)) {
    return;
  }
  if (current === '') {
    writeFileSync(file, `${line}\n`);
  } else {
    appendFileSync(file, `${current.endsWith('\n') ? '' : '\n'}${line}\n`);
  }
}

/** Returns the exit code. */
export async function main(argv: string[]): Promise<number> {
  const { positionals, values } = parseArgs({
    args: argv,
    allowPositionals: true,
    strict: false,
    options: {
      input: { type: 'string' },
      output: { type: 'string' },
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
  try {
    const files = await generateClient(moduleDocuments(input), {
      cwd,
      ...(typeof values.fetch === 'string' ? { fetch: values.fetch } : {}),
    });
    const changed = changedFiles(output, files);
    const shown = relative(cwd, output).replace(/\\/g, '/');
    if (command === 'check') {
      if (!changed.length) {
        return 0;
      }
      console.error(
        `${shown} is out of date with ${relative(cwd, input)} (${changed.slice(0, maxChangedShown).join(', ')}${changed.length > maxChangedShown ? ', ...' : ''}). Run: moderato-api generate`,
      );
      return 1;
    }
    if (changed.length) {
      writeClient(output, files);
    }
    ensureGitattributes(cwd, output);
    console.log(`${shown} ${changed.length ? 'written' : 'up to date'}`);
    return 0;
  } catch (e) {
    console.error(e instanceof Error ? e.message : String(e));
    return 1;
  }
}
