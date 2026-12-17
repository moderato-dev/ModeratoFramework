import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname, relative, resolve } from 'node:path';
import { parseArgs } from 'node:util';
import { generateSchema } from './generate.js';

const usage = `Usage: moderato-api <generate|check> --input <openapi.json> --output <schema.gen.ts> [--cwd <dir>]

  generate   Write the typed client schema from the committed OpenAPI document (written by the .NET host build)
  check      Exit 1 when the schema differs from what generate would write (CI drift check)`;

/** Returns the exit code. */
export async function main(argv: string[]): Promise<number> {
  const { positionals, values } = parseArgs({
    args: argv,
    allowPositionals: true,
    strict: false,
    options: { input: { type: 'string' }, output: { type: 'string' }, cwd: { type: 'string' } },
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
    const document = JSON.parse(readFileSync(input, 'utf8')) as Record<string, unknown>;
    const text = await generateSchema(document, { source: relative(cwd, input).replace(/\\/g, '/') });
    const current = existsSync(output) ? readFileSync(output, 'utf8').replace(/\r\n/g, '\n') : undefined;
    if (command === 'check') {
      if (current === text) return 0;
      console.error(`${relative(cwd, output)} is out of date with ${relative(cwd, input)}. Run: moderato-api generate`);
      return 1;
    }
    if (current !== text) {
      mkdirSync(dirname(output), { recursive: true });
      writeFileSync(output, text);
    }
    console.log(`${relative(cwd, output)} ${current === text ? 'up to date' : 'written'}`);
    return 0;
  } catch (e) {
    console.error(e instanceof Error ? e.message : String(e));
    return 1;
  }
}
