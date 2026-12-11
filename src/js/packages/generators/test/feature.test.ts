import { describe, expect, it } from 'vitest';
import { featureNames, featureTemplate, renderFeature, validateFeatureName } from '../src/index.js';

const options = { name: 'customer-notes', scope: '@acme', moderatoVersion: '0.1.0' };

describe('Feature names', () => {
  it('derive every spelling from kebab-case', () => {
    expect(featureNames('customer-notes')).toEqual({
      kebab: 'customer-notes',
      pascal: 'CustomerNotes',
      camel: 'customerNotes',
      title: 'Customer notes',
    });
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
    peerDependencies: Record<string, string>;
    devDependencies: Record<string, string>;
    scripts: Record<string, string>;
  };

  it('is a package of the app scope that uses the chosen framework version', () => {
    expect(template.directory).toBe('features-customer-notes');
    expect(pkg.name).toBe('@acme/features-customer-notes');
    expect(pkg.peerDependencies['@moderato/shell']).toBe('0.1.0');
    expect(pkg.devDependencies['@moderato/ui-tailwind']).toBe('0.1.0');
  });

  it('pins every tool version exactly', () => {
    for (const [name, version] of Object.entries(pkg.devDependencies)) {
      if (!name.startsWith('@moderato/')) expect(version, name).toMatch(/^\d+\.\d+\.\d+$/);
    }
  });

  it('fails the build when generated code drifts from its sources', () => {
    expect(pkg.scripts['build']).toContain('moderato-api check');
    expect(pkg.scripts['build']).toContain('moderato-i18n check');
  });

  it('lints with the feature boundaries', () => {
    expect(template.files['eslint.config.js']).toContain("role: 'feature'");
  });

  it('has the same keys in every language', () => {
    const keys = (language: string) =>
      Object.keys(JSON.parse(template.files[`src/locales/${language}.json`]!) as object)
        .filter((k) => !k.startsWith('@'))
        .sort();
    for (const language of ['nl', 'fr', 'de']) expect(keys(language), language).toEqual(keys('en'));
  });

  it('loads its pages lazily and guards navigation with a permission', () => {
    expect(template.files['src/routes.ts']).toContain(
      "lazyRouteComponent(() => import('./pages/CustomerNotesListPage.js'), 'CustomerNotesListPage')",
    );
    expect(template.files['src/index.ts']).toContain("permission: 'customer-notes.read'");
  });

  it('keeps UI plumbing out: pages use contract components only', () => {
    const page = template.files['src/pages/CustomerNotesListPage.tsx']!;
    expect(page).toContain("from '@moderato/ui-contracts'");
    expect(page).not.toMatch(/className=|<div|<table/);
  });
});

describe('Rendering a feature', () => {
  it('adds the generated API and message types, so it builds at once', async () => {
    const feature = await renderFeature(options);
    expect(feature.files['src/api/schema.gen.ts']).toContain('"/customer-notes/{id}"');
    expect(feature.files['src/locales/messages.gen.ts']).toContain("'customer-notes': CustomerNotesMessages");
  });
});
