// turbo gen discovers this file (it compiles TypeScript itself).
import type { PlopTypes } from '@turbo/gen';
import { registerModeratoGenerators } from '../../src/index.js';

export default function generators(plop: PlopTypes.NodePlopAPI): void {
  registerModeratoGenerators(plop);
}
