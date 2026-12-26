import { describe, expect, it } from 'vitest';
import { existsSync, mkdtempSync, readFileSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import {
  featureNames,
  featureTemplate,
  renderFeature,
  validateFeatureName,
  writeFeature,
} from '../src/index.js';

const options = {
  name: 'customer-notes',
  scope: '@acme',
  app: 'Acme',
  module: 'Notes',
  moderatoVersion: '0.1.0',
};

describe('Feature names', () => {
  it('derive every spelling from kebab-case', () => {
    expect(featureNames('customer-notes')).toEqual({
      kebab: 'customer-notes',
      pascal: 'CustomerNotes',
      camel: 'customerNotes',
      title: 'Customer notes',
      item: { kebab: 'customer-note', pascal: 'CustomerNote', camel: 'customerNote' },
    });
  });

  it.each([
    ['categories', 'category'],
    ['addresses', 'address'],
    ['branches', 'branch'],
    ['boxes', 'box'],
    ['statuses', 'status'],
    ['purchases', 'purchase'],
    ['warehouses', 'warehouse'],
    ['menus', 'menu'],
    ['status', 'status'],
    ['analysis', 'analysis'],
    ['stock', 'stock'],
  ])('name one item of %s %s', (name, item) => {
    expect(featureNames(name).item.kebab).toBe(item);
  });

  it('drop a features- prefix', () => {
    expect(featureNames('features-accounts').kebab).toBe('accounts');
  });

  it.each(['Accounts', 'customer_notes', '-x', '1st', ''])('reject %j', (name) => {
    expect(validateFeatureName(name)).toMatch(/kebab-case/);
  });
});

describe('The feature template', () => {
  const template = featureTemplate(options);
  const pkg = JSON.parse(template.files['package.json']!) as {
    name: string;
    dependencies: Record<string, string>;
    peerDependencies: Record<string, string>;
    devDependencies: Record<string, string>;
    scripts: Record<string, string>;
  };

  it('is a package of the app scope that uses the chosen framework version', () => {
    expect(template.directory).toBe('customer-notes');
    expect(pkg.name).toBe('@acme/features-customer-notes');
    expect(pkg.peerDependencies['@moderato-dev/shell']).toBe('0.1.0');
    expect(pkg.devDependencies['@moderato-dev/ui-tailwind']).toBe('0.1.0');
  });

  it('tests its pages with the components of the Tailwind adapter', () => {
    expect(template.files['vitest.config.ts']).toContain(
      "moderatoUi({ combine: ['@moderato-dev/ui-tailwind'], typesFile: false })",
    );
  });

  it('pins every tool version exactly', () => {
    for (const [name, version] of Object.entries(pkg.devDependencies)) {
      if (!name.startsWith('@moderato-dev/')) {
        expect(version, name).toMatch(/^\d+\.\d+\.\d+$/);
      }
    }
  });

  it('fails the build when its message types drift from the base locale', () => {
    expect(pkg.scripts['build']).toContain('moderato-i18n check');
  });

  it("calls its module through the app's one API client, generated once in src/web/api (#284)", () => {
    expect(pkg.dependencies['@acme/api']).toBe('workspace:*');
    expect(JSON.stringify(pkg.scripts)).not.toContain('moderato-api');
    expect(pkg.devDependencies['orval']).toBeUndefined();
    expect(Object.keys(template.files).filter((f) => f.startsWith('src/api/'))).toEqual([]);
    expect(template.files['src/queries.ts']).toContain(
      "import { getCustomerNoteQuery, listCustomerNotesQuery } from '@acme/api/notes';",
    );
    expect(template.files['src/index.ts']).not.toContain('Queries');
  });

  it('lints with the feature boundaries', () => {
    expect(template.files['eslint.config.js']).toContain("role: 'feature'");
  });

  it('has the same keys in every language', () => {
    const keys = (language: string) =>
      Object.keys(JSON.parse(template.files[`src/locales/${language}.json`]!) as object)
        .filter((k) => !k.startsWith('@'))
        .sort();
    const all = featureTemplate({ ...options, languages: ['en', 'nl', 'fr', 'de'] });
    const allKeys = (language: string) =>
      Object.keys(JSON.parse(all.files[`src/locales/${language}.json`]!) as object)
        .filter((k) => !k.startsWith('@'))
        .sort();
    for (const language of ['nl', 'fr', 'de']) {
      expect(allKeys(language), language).toEqual(allKeys('en'));
    }
    expect(keys('nl')).toEqual(keys('en'));
  });

  it('ships English and Dutch unless the app configures other languages', () => {
    expect(
      Object.keys(template.files)
        .filter((f) => f.startsWith('src/locales/'))
        .sort(),
    ).toEqual(['src/locales/en.json', 'src/locales/nl.json']);
    expect(template.files['src/i18n.ts']).not.toContain("'./locales/fr.json'");
    const french = featureTemplate({ ...options, languages: ['en', 'fr'] });
    expect(french.files['src/locales/fr.json']).toBeDefined();
    expect(french.files['src/i18n.ts']).toContain("fr: () => import('./locales/fr.json'");
  });

  it('starts a language without starter translations from the base language, to be translated', () => {
    const other = featureTemplate({ ...options, languages: ['en', 'pt-BR'] });
    expect(other.files['src/locales/pt-BR.json']).toBe(other.files['src/locales/en.json']);
    expect(other.files['src/i18n.ts']).toContain("'pt-BR': () => import('./locales/pt-BR.json'");
  });

  it('takes the first language as the base: its file is the source of the typed keys', () => {
    expect(featureTemplate({ ...options, languages: ['fr', 'en'] }).baseLocalePath).toBe(
      'src/locales/fr.json',
    );
  });

  it('can use the form helpers of the shell: @tanstack/react-form is a peer and dev dependency', () => {
    expect(pkg.peerDependencies['@tanstack/react-form']).toBeDefined();
    expect(pkg.devDependencies['@tanstack/react-form']).toMatch(/^\d+\.\d+\.\d+$/);
  });

  it('can write a form schema: zod (v4, zod/mini) is a peer and dev dependency', () => {
    expect(pkg.peerDependencies.zod).toMatch(/^\^4\./);
    expect(pkg.devDependencies.zod).toMatch(/^4\.\d+\.\d+$/);
  });

  it('has a translatable navigation label', () => {
    expect(template.files['src/index.ts']).toContain(
      "labelKey: 'title', namespace: 'customer-notes'",
    );
  });

  it('polyfills what jsdom lacks and waits long enough for lazy routes in its test setup', () => {
    const setup = template.files['test/setup.ts']!;
    expect(setup).toContain('showModal');
    expect(setup).toContain('asyncUtilTimeout');
  });

  it('gives each page test file time for its first lazy route', () => {
    expect(template.files['vitest.config.ts']).toContain('testTimeout: 15_000');
  });

  it('loads its pages lazily and guards navigation with a permission', () => {
    expect(template.files['src/routes.ts']).toContain(
      "lazyPage(() => import('./pages/CustomerNotesListPage/CustomerNotesListPage.js'), 'CustomerNotesListPage')",
    );
    expect(template.files['src/index.ts']).toContain("permission: 'notes.customer-notes.list'");
  });

  it('calls its module under /api/<module>/<feature>, as the host mounts it (ADR-0044)', () => {
    expect(template.files['test/app.tsx']).toContain(
      "url.pathname === '/api/notes/customer-notes'",
    );
  });

  it('fakes a page of the default size, not a literal number', () => {
    const test = template.files['test/app.tsx'];
    expect(test).toContain('pageSize: defaultPageSize');
    expect(test).toContain("import { defaultPageSize } from '@moderato-dev/api';");
  });

  it('keeps the list state in the URL with useListSearch (ADR-0056)', () => {
    const page = template.files['src/pages/CustomerNotesListPage/CustomerNotesListPage.tsx'];
    expect(page).toContain('const list = useListSearch(route);');
    expect(page).toContain('{...list.table}');
    expect(page).toContain('list.pagination(data)');
    expect(page).not.toContain('useNavigate');
    expect(template.files['src/search.ts']).toBeUndefined();
    expect(template.files['src/routes.ts']).toContain('...urlState(customerNotesSearch),');
    expect(template.files['src/routes.ts']).not.toContain('stripSearchParams');
  });

  it('searches the list with the ?q= of the URL', () => {
    const page = template.files['src/pages/CustomerNotesListPage/CustomerNotesListPage.tsx'];
    expect(page).toContain('value={list.filters.q}');
    expect(page).toContain('list.setFilters({ q })');
    expect(page).toContain('testId="customer-notes-search"');
    expect(template.files['src/queries.ts']).toContain('Search: q');
  });

  it('opens the detail page of an item from the list', () => {
    expect(template.files['src/pages/CustomerNotesListPage/CustomerNotesListPage.tsx']).toContain(
      'to={`/customer-notes/${item.id}`}',
    );
    expect(template.files['src/routes.ts']).toContain("path: 'customer-notes/$id'");
    expect(template.files['src/index.ts']).toContain(
      'routes: [customerNotesListRoute, customerNotesDetailRoute]',
    );
    expect(
      template.files['src/pages/CustomerNotesDetailPage/CustomerNotesDetailPage.tsx'],
    ).toContain('useSuspenseQuery(getCustomerNote(id))');
  });

  it('keeps UI plumbing out: pages use contract components only', () => {
    const page = template.files['src/pages/CustomerNotesListPage/CustomerNotesListPage.tsx']!;
    expect(page).toContain("from '@moderato-dev/ui-contracts/components'");
    expect(page).not.toMatch(/className=|<div|<table/);
  });
});

describe('Rendering a feature', () => {
  it('adds the message types, so it builds once the API client holds its module', async () => {
    const feature = await renderFeature(options);
    expect(feature.files['src/locales/messages.gen.ts']).toContain(
      "'customer-notes': CustomerNotesMessages",
    );
    expect(
      Object.keys(feature.files).filter((f) => f.includes('generated') || f === '.gitattributes'),
    ).toEqual([]);
  });

  // What the kebabCase form of `dotnet new moderato-module` makes of the same name: the module's route, tag and client folder.
  it.each([
    ['CustomerNotes', 'customer-notes'],
    ['HRModule', 'hr-module'],
    ['CRM', 'crm'],
    ['OAuth2Clients', 'o-auth-2-clients'],
  ])('module %s is the folder %s of the client and its route', (module, kebab) => {
    const files = featureTemplate({ ...options, module }).files;
    expect(files['src/queries.ts']).toContain(`from '@acme/api/${kebab}'`);
    expect(files['test/app.tsx']).toContain(`url.pathname === '/api/${kebab}/customer-notes'`);
  });

  it('writeFeature writes the files and refuses an existing feature', async () => {
    const app = mkdtempSync(join(tmpdir(), 'moderato-feature-'));
    try {
      const root = await writeFeature(join(app, 'src', 'web', 'features'), options, existsSync);
      expect(readFileSync(join(root, 'src/queries.ts'), 'utf8')).toContain(
        'listCustomerNotesQuery',
      );
      await expect(
        writeFeature(join(app, 'src', 'web', 'features'), options, existsSync),
      ).rejects.toThrow(/already exists/);
    } finally {
      rmSync(app, { recursive: true, force: true });
    }
  });
});

describe('The tests of a generated feature', () => {
  it('locate by role or test id, never by text', () => {
    const files = featureTemplate(options).files;
    for (const page of ['CustomerNotesListPage', 'CustomerNotesDetailPage']) {
      expect(files[`src/pages/${page}/${page}.test.tsx`], page).not.toMatch(
        /By(Label)?Text\(|ByRole\('(?!rowheader)\w+', \{[^}]*name:/,
      );
    }
    expect(files['src/pages/CustomerNotesListPage/CustomerNotesListPage.tsx']).toContain(
      'testId="item-count"',
    );
  });
});
