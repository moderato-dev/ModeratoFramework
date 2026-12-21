// Ships the contract stories as source next to the built contracts: an adapter's Storybook compiles them.
import { cpSync, globSync } from 'node:fs';

for (const file of globSync('**/*.stories.tsx', { cwd: 'src' })) {
  cpSync(`src/${file}`, `dist/${file}`);
}
