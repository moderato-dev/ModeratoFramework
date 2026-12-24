import { posix, join } from 'node:path';
import { walk } from './walk.mjs';

/** Ids of the .NET packages in the repo: every `Moderato.*` project under src/dotnet except the tests beside a module. */
export const packageIds = (root) => walk(join(root, 'src', 'dotnet'), { skip: ['bin', 'obj', 'node_modules'] })
  .filter((file) => file.endsWith('.csproj'))
  .map((file) => posix.basename(file, '.csproj'))
  .filter((id) => id.startsWith('Moderato.') && !id.endsWith('.Tests'));
