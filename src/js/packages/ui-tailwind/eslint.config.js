import { moderato } from '@moderato/eslint-config';

export default moderato({ tsconfigRootDir: import.meta.dirname, role: 'ui-adapter', ignores: ['storybook-static/**'] });
