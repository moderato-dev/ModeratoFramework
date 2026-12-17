// Classifiers take root-relative POSIX paths (see paths.mjs).
export const isReference = (f) => f.endsWith('.md') && !f.endsWith('SKILL.md') && !f.endsWith('README.md') && !f.includes('/_');
export const isAdr = (f) => /(^|\/)\d{4}-[^/]*\.md$/.test(f) && !f.endsWith('0000-template.md');
export const isSizeLimitedReference = (f) => /(^|\/)(references|checklists|versions)\//.test(f);
