import { moderato } from './dist/index.js';

export default moderato({
  tsconfigRootDir: import.meta.dirname,
  role: 'node',
  ignores: ['test/fixtures/**'],
});
