import { moderato } from '@moderato/eslint-config';

export default moderato({
  tsconfigRootDir: import.meta.dirname,
  role: 'library',
  ignores: ['test/fixtures/**', 'bin/**'],
});
