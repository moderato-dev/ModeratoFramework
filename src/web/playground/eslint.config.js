import { moderato } from '@moderato-dev/eslint-config';

export default moderato({
  tsconfigRootDir: import.meta.dirname,
  role: 'app',
  ignores: ['dist/**', 'public/mockServiceWorker.js'],
});
