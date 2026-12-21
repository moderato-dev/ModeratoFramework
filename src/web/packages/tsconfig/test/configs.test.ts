import { fileURLToPath } from 'node:url';
import { join } from 'node:path';
import ts from 'typescript';
import { describe, expect, it } from 'vitest';

const here = fileURLToPath(new URL('.', import.meta.url));
const configDir = join(here, '..');
type Config = 'library' | 'app' | 'node';

/** Compiles in-memory files under `test/virtual/` with one of the shipped configs; returns the diagnostic codes. */
function diagnosticsFor(config: Config, source: string, dependency = ''): number[] {
  const parsed = ts.getParsedCommandLineOfConfigFile(
    join(configDir, `${config}.json`),
    { noEmit: true },
    {
      ...ts.sys,
      onUnRecoverableConfigFileDiagnostic: (d) => {
        throw new Error(ts.flattenDiagnosticMessageText(d.messageText, '\n'));
      },
    },
  );
  if (!parsed) {
    throw new Error(`Cannot read ${config}.json`);
  }
  const probe = join(here, 'virtual', 'probe.ts');
  const files = new Map([
    [ts.sys.resolvePath(probe), source],
    [ts.sys.resolvePath(join(here, 'virtual', 'dependency.ts')), dependency],
  ]);
  const options = { ...parsed.options, types: [] };
  const host = ts.createCompilerHost(options);
  const getSourceFile = host.getSourceFile.bind(host);
  host.getSourceFile = (name, languageVersion, ...rest) => {
    const text = files.get(ts.sys.resolvePath(name));
    return text === undefined
      ? getSourceFile(name, languageVersion, ...rest)
      : ts.createSourceFile(name, text, languageVersion);
  };
  const fileExists = host.fileExists.bind(host);
  host.fileExists = (name) => files.has(ts.sys.resolvePath(name)) || fileExists(name);
  const virtualDir = ts.sys.resolvePath(join(here, 'virtual'));
  host.directoryExists = (name) =>
    ts.sys.resolvePath(name) === virtualDir || ts.sys.directoryExists(name);
  const program = ts.createProgram([probe], options, host);
  return ts.getPreEmitDiagnostics(program).map((d) => d.code);
}

// Every test builds a TypeScript program: seconds on a loaded CI runner, beyond Vitest's 5 s default.
const typeChecking = { timeout: 30_000 };

describe.each(['library', 'app', 'node'] as const)('the %s config', (config) => {
  it('accepts strictly typed code', typeChecking, () => {
    expect(
      diagnosticsFor(config, 'export const add = (a: number, b: number): number => a + b;\n'),
    ).toEqual([]);
  });

  it('rejects implicit any', typeChecking, () => {
    expect(diagnosticsFor(config, 'export const echo = (value) => value;\n')).toContain(7006);
  });

  it('treats indexed access as possibly undefined', typeChecking, () => {
    const source = 'const list: string[] = [];\nexport const first: string = list[0];\n';
    expect(diagnosticsFor(config, source)).toContain(2322);
  });

  it('rejects unused locals', typeChecking, () => {
    expect(diagnosticsFor(config, 'export function f(): void { const unused = 1; }\n')).toContain(
      6133,
    );
  });

  it('requires type-only imports to be marked as such', typeChecking, () => {
    const extension = config === 'app' ? '' : '.js';
    const source = `import { Thing } from './dependency${extension}';\nexport type T = Thing;\n`;
    expect(diagnosticsFor(config, source, 'export interface Thing { a: number }\n')).toContain(
      1484,
    );
  });
});

describe('the library config', () => {
  it(
    'requires file extensions on relative imports so Node can run the output',
    typeChecking,
    () => {
      const source = "import { a } from './dependency';\nexport const b = a;\n";
      // 2834 = extension required; 2835 = the same, with a "did you mean './dependency.js'?" hint when TypeScript can see the file
      // (differs per environment for these virtual files).
      expect(diagnosticsFor('library', source, 'export const a = 1;\n')).toSatisfy(
        (codes: number[]) => codes.includes(2834) || codes.includes(2835),
      );
    },
  );
});
