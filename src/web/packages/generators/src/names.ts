/** Names derived from the feature name the developer types (`customer-notes`). */
export interface FeatureNames {
  /** `customer-notes`: URL segment, i18n namespace, package suffix. */
  kebab: string;
  /** `CustomerNotes`: components and types. */
  pascal: string;
  /** `customerNotes`: values. */
  camel: string;
  /** `Customer notes`: default English title. */
  title: string;
  /** `CustomerNote`: one item, the `--aggregate` of the backend template (its area is the plural). */
  item: { pascal: string; camel: string; kebab: string };
}

const kebabPattern = /^[a-z][a-z0-9]*(-[a-z0-9]+)*$/;

export function validateFeatureName(input: string): true | string {
  return kebabPattern.test(input)
    ? true
    : 'Use kebab-case: lower-case letters and digits, words separated by "-" (e.g. customer-notes).';
}

// `categories` → `category`, `addresses` → `address`; the item of an irregular plural is renamed by hand.
const singularOf = (plural: string) =>
  plural
    .replace(/ies$/, 'y')
    .replace(/(ss|x|ch|sh|(?<![ao])us)es$/, '$1')
    .replace(/(?<!s|i|tu)s$/, '');

const pascalOf = (kebab: string) =>
  kebab
    .split('-')
    .map((w) => w.charAt(0).toUpperCase() + w.slice(1))
    .join('');

const camelOf = (pascal: string) => pascal.charAt(0).toLowerCase() + pascal.slice(1);

export function featureNames(input: string): FeatureNames {
  const kebab = input.trim().replace(/^features-/, '');
  if (validateFeatureName(kebab) !== true) {
    throw new Error(`Invalid feature name "${input}".`);
  }
  const pascal = pascalOf(kebab);
  const title = kebab.replaceAll('-', ' ');
  const item = singularOf(kebab);
  return {
    kebab,
    pascal,
    camel: camelOf(pascal),
    title: title.charAt(0).toUpperCase() + title.slice(1),
    item: { kebab: item, pascal: pascalOf(item), camel: camelOf(pascalOf(item)) },
  };
}

/**
 * `CustomerNotes` → `customer-notes`, `HRModule` → `hr-module`: the module's URL segment and its folder in the API client, as the
 * `kebabCase` form of `dotnet new moderato-module` spells it (a run of digits is a word too).
 */
export const kebabOf = (pascal: string) =>
  pascal
    .replace(
      /(?<=[a-z])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])|(?<=[A-Za-z])(?=\d)|(?<=\d)(?=[A-Za-z])/g,
      '-',
    )
    .toLowerCase();
