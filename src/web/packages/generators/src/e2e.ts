import { existsSync, mkdirSync, writeFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { featureNames, type FeatureNames } from './names.js';

/** Where the app keeps its end-to-end flows: a folder per feature, `shared/` for sign-in and personas. */
export const e2eTestsPath = 'src/e2e/tests';

/**
 * The end-to-end folder of a new feature (`src/e2e/tests/<kebab>/`): its spec, its actions (layers 2 and 3) and one page object
 * per page (`pages/<Page>.ts`, layer 1). Locators: test id for actions and state, role for structure, never translated text.
 */
export function featureE2e(options: { name: string }): Record<string, string> {
  const n = featureNames(options.name);
  const folder = `${e2eTestsPath}/${n.kebab}`;
  return {
    [`${folder}/${n.kebab}.spec.ts`]: spec(n),
    [`${folder}/actions.ts`]: actions(n),
    [`${folder}/pages/${n.pascal}ListPage.ts`]: listPageObject(n),
  };
}

/** Writes the feature's end-to-end folder when the app has `src/e2e/tests` (the template ships it); false when it has none or the folder exists. */
export function writeFeatureE2e(appRoot: string, options: { name: string }): boolean {
  const { kebab } = featureNames(options.name);
  if (!existsSync(join(appRoot, e2eTestsPath)) || existsSync(join(appRoot, e2eTestsPath, kebab))) {
    return false;
  }
  for (const [path, content] of Object.entries(featureE2e(options))) {
    const target = join(appRoot, path);
    mkdirSync(dirname(target), { recursive: true });
    writeFileSync(target, content);
  }
  return true;
}

const spec = (n: FeatureNames) => `import { expect, test } from '@playwright/test';
import { open${n.pascal} } from './actions.js';

test.describe('${n.title}', { tag: '@${n.kebab}' }, () => {
  test('a user opens the list of ${n.title.toLowerCase()}', async ({ page }) => {
    const list = await open${n.pascal}(page);

    await expect(list.items).toBeVisible();
  });
});
`;

const actions = (n: FeatureNames) => `import type { Page } from '@playwright/test';
import { openTheApp } from '../shared/sign-in.js';
import { ${n.pascal}ListPage } from './pages/${n.pascal}ListPage.js';

/** Layers 2 and 3: the actions and flows of ${n.title.toLowerCase()}, built from its page objects. */

export async function open${n.pascal}(page: Page): Promise<${n.pascal}ListPage> {
  await openTheApp(page, '/${n.kebab}');
  return new ${n.pascal}ListPage(page);
}
`;

const listPageObject = (n: FeatureNames) => `import type { Locator, Page } from '@playwright/test';

/** Layer 1: the list page of ${n.title.toLowerCase()} (src/web-features/${n.kebab}, ${n.pascal}ListPage). */
export class ${n.pascal}ListPage {
  readonly items: Locator;

  constructor(page: Page) {
    this.items = page.getByRole('grid');
  }
}
`;
