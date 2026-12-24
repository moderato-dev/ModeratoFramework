// Classifiers take root-relative POSIX paths (see paths.mjs).
export const isReference = (f) => f.endsWith('.md') && !f.endsWith('SKILL.md') && !f.endsWith('README.md') && !f.includes('/_');
export const isAdr = (f) => /(^|\/)\d{4}-[^/]*\.md$/.test(f) && !f.endsWith('0000-template.md');
export const isSizeLimitedReference = (f) => /(^|\/)(references|checklists|versions)\//.test(f);
/** The generated page of one UI component: found through the catalogue, not listed as a reference. */
export const isComponentPage = (f) => f.includes('/references/components/');
