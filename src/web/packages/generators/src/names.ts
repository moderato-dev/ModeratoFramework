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
}

const kebabPattern = /^[a-z][a-z0-9]*(-[a-z0-9]+)*$/;

export function validateFeatureName(input: string): true | string {
  return kebabPattern.test(input)
    ? true
    : 'Use kebab-case: lower-case letters and digits, words separated by "-" (e.g. customer-notes).';
}

export function featureNames(input: string): FeatureNames {
  const kebab = input.trim().replace(/^features-/, '');
  if (validateFeatureName(kebab) !== true) {
    throw new Error(`Invalid feature name "${input}".`);
  }
  const words = kebab.split('-');
  const pascal = words.map((w) => w.charAt(0).toUpperCase() + w.slice(1)).join('');
  const title = words.join(' ');
  return {
    kebab,
    pascal,
    camel: pascal.charAt(0).toLowerCase() + pascal.slice(1),
    title: title.charAt(0).toUpperCase() + title.slice(1),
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
