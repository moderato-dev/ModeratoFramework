import { moderato } from '@moderato/eslint-config';

export default moderato({
  tsconfigRootDir: import.meta.dirname,
  role: 'app',
  ignores: ['dist/**', 'public/mockServiceWorker.js'],
});
