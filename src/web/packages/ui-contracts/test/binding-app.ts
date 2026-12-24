import {
  mkdirSync,
  mkdtempSync,
  readFileSync,
  realpathSync,
  rmSync,
  symlinkSync,
  writeFileSync,
} from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import ts from 'typescript';
import type { InlineConfig } from 'vite';
import { onTestFinished } from 'vitest';
import { contractNames } from '../src/index.js';
import { moderatoUi, type ModeratoUiOptions } from '../src/vite/index.js';

export const packageRoot = fileURLToPath(new URL('..', import.meta.url));

type Files = Record<string, string>;

const packageFiles = (name: string, manifest: object, files: Files): Files => {
  const folder = `node_modules/${name}`;
  return Object.fromEntries([
    [
      `${folder}/package.json`,
      JSON.stringify({ name, version: '1.0.0', type: 'module', sideEffects: false, ...manifest }),
    ],
    ...Object.entries(files).map(([file, code]) => [`${folder}/${file}`, code]),
  ]) as Files;
};

const entry = { '.': { types: './index.d.ts', default: './index.js' } };

// An implementation of base contracts: every component renders its own name.
export const baseSet = (name: string, components: readonly string[] = contractNames): Files =>
  packageFiles(
    name,
    { exports: entry, peerDependencies: { '@moderato-dev/ui-contracts': '*' } },
    {
      'index.js': [
        `import { createElement } from 'react';`,
        ...components.map(
          (c) =>
            `export const ${c} = ({ children }) => createElement('div', null, '${name}:${c} ', children);`,
        ),
      ].join('\n'),
      'index.d.ts': [
        `import type { UiComponents } from '@moderato-dev/ui-contracts';`,
        ...components.map((c) => `export declare const ${c}: UiComponents['${c}'];`),
      ].join('\n'),
    },
  );

// The test-only UI module: its contract package, an implementation, and a feature that knows the contract only.
const mapContracts = packageFiles(
  '@acme/ui-map-contracts',
  {
    moderato: { uiContracts: true },
    exports: {
      ...entry,
      './components': { types: './components.d.ts', default: './components.js' },
    },
    peerDependencies: { '@moderato-dev/ui-contracts': '*' },
  },
  {
    'index.js': 'export {};',
    'index.d.ts': 'export interface MapProps { latitude: number; longitude: number }',
    'components.js': `import { unboundComponent } from '@moderato-dev/ui-contracts';
export const Map = unboundComponent('Map');`,
    'components.d.ts': `import type { ComponentType } from 'react';
import type { MapProps } from './index.js';
export declare const Map: ComponentType<MapProps>;`,
  },
);

const mapSet = packageFiles(
  '@acme/ui-map-leaflet',
  { exports: entry, peerDependencies: { '@acme/ui-map-contracts': '*' } },
  {
    'index.js': `export const Map = ({ latitude }) => 'leaflet map at ' + latitude;`,
    'index.d.ts': `import type { MapProps } from '@acme/ui-map-contracts';
export declare const Map: (props: MapProps) => string;`,
  },
);

const venues = packageFiles(
  '@acme/features-venues',
  {
    exports: entry,
    peerDependencies: { '@acme/ui-map-contracts': '*', '@moderato-dev/ui-contracts': '*' },
  },
  {
    'index.js': `import { createElement } from 'react';
import { Map } from '@acme/ui-map-contracts/components';
import { Button } from '@moderato-dev/ui-contracts/components';
export const Venue = () => [
  createElement(Button, { key: 'button' }, 'Book'),
  createElement(Map, { key: 'map', latitude: 51, longitude: 4 }),
];`,
    'index.d.ts': `import type { ReactNode } from 'react';
export declare const Venue: () => ReactNode;`,
  },
);

// This package as an installed one, on its sources: its exports point at `src` instead of `dist`.
function linkContracts(root: string) {
  const manifest = readFileSync(join(packageRoot, 'package.json'), 'utf8')
    .replace(/\.\/dist\/([\w/-]+)\.d\.ts/g, './src/$1.ts')
    .replace(/\.\/dist\/([\w/-]+)\.js/g, './src/$1.ts');
  const folder = join(root, 'node_modules/@moderato-dev/ui-contracts');
  mkdirSync(folder, { recursive: true });
  writeFileSync(join(folder, 'package.json'), manifest);
  symlinkSync(join(packageRoot, 'src'), join(folder, 'src'));
}

export interface BindingApp {
  root: string;
  config: (options: ModeratoUiOptions) => InlineConfig;
  read: (file: string) => string;
  // The type errors of `src`, one text per error.
  typeErrors: () => string[];
}

// A small app on disk with the feature `@acme/features-venues`, which needs `Map` of a second contract package.
export function bindingApp(files: Files = {}, installContracts = linkContracts): BindingApp {
  const root = realpathSync(mkdtempSync(join(tmpdir(), 'moderato-ui-')));
  onTestFinished(() => {
    rmSync(root, { recursive: true, force: true });
  });
  const all: Files = {
    'package.json': JSON.stringify({
      name: '@acme/web',
      type: 'module',
      dependencies: { '@acme/features-venues': '*', '@moderato-dev/ui-contracts': '*' },
    }),
    'src/main.ts': `import { Venue } from '@acme/features-venues';
export const page = Venue;`,
    ...baseSet('@acme/ui-base'),
    ...mapContracts,
    ...mapSet,
    ...venues,
    ...files,
  };
  for (const [file, code] of Object.entries(all)) {
    mkdirSync(dirname(join(root, file)), { recursive: true });
    writeFileSync(join(root, file), code);
  }
  installContracts(root);
  mkdirSync(join(root, 'node_modules/@types'), { recursive: true });
  for (const name of ['react', 'react-dom', '@types/react', '@types/node']) {
    symlinkSync(
      realpathSync(join(packageRoot, 'node_modules', name)),
      join(root, 'node_modules', name),
    );
  }
  return {
    root,
    read: (file) => readFileSync(join(root, file), 'utf8'),
    config: (options) => ({
      root,
      configFile: false,
      logLevel: 'silent',
      plugins: [moderatoUi(options)],
      build: {
        minify: false,
        rolldownOptions: {
          input: join(root, 'src/main.ts'),
          preserveEntrySignatures: 'strict',
          external: [/^react/],
        },
      },
    }),
    typeErrors: () => {
      const program = ts.createProgram(ts.sys.readDirectory(join(root, 'src'), ['.ts', '.tsx']), {
        strict: true,
        noEmit: true,
        skipLibCheck: true,
        target: ts.ScriptTarget.ES2023,
        module: ts.ModuleKind.ESNext,
        moduleResolution: ts.ModuleResolutionKind.Bundler,
        jsx: ts.JsxEmit.ReactJSX,
        types: [],
      });
      return ts
        .getPreEmitDiagnostics(program)
        .map((d) => ts.flattenDiagnosticMessageText(d.messageText, '\n'));
    },
  };
}
