import { moderato } from '@moderato-dev/eslint-config';

export default moderato({
  tsconfigRootDir: import.meta.dirname,
  role: 'node',
  ignores: ['bin/**'],
});
