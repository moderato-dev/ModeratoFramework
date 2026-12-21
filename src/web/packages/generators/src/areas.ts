import { existsSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';

/** Where the app lists its end-to-end areas (`scripts/e2e/affected-tags.mjs` reads it). */
export const areasPath = 'src/e2e/areas.json';

interface Areas {
  all?: string[];
  areas: Record<string, string[]>;
}

/**
 * Adds the area of a new feature to the text of `areas.json`: tag `@<kebab>`, selected by changes in the feature package and in
 * its end-to-end folder (`src/e2e/tests/<kebab>/`). The backend module's folder (`src/<Module>/`) is not known here: the developer adds it (new-feature skill).
 * An existing tag is left as it is.
 */
export function wireFeatureIntoAreas(
  areasJson: string,
  feature: { kebab: string; directory: string },
): string {
  const areas = JSON.parse(areasJson) as Areas;
  const tag = `@${feature.kebab}`;
  areas.areas[tag] ??= [
    `${feature.directory.replace(/\/?$/, '/')}${feature.kebab}/`,
    `src/e2e/tests/${feature.kebab}/`,
  ];
  return `${JSON.stringify(areas, null, 2)}\n`;
}

/** Wires the feature into the app's `areas.json` when the app has one (the template ships it); false when it has none. */
export function wireFeatureIntoAreasFile(
  appRoot: string,
  feature: { kebab: string; directory: string },
): boolean {
  const file = join(appRoot, areasPath);
  if (!existsSync(file)) {
    return false;
  }
  writeFileSync(file, wireFeatureIntoAreas(readFileSync(file, 'utf8'), feature));
  return true;
}
