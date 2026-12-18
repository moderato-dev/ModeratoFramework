// `pnpm gen:feature` (turbo gen) discovers this file. The only question left is the feature's name.
import { registerModeratoGenerators } from '@moderato-dev/generators';
import type { PlopTypes } from '@turbo/gen';

export default function generators(plop: PlopTypes.NodePlopAPI): void {
  registerModeratoGenerators(plop, { directory: 'src/js/features', scope: '@ticketing', app: 'Ticketing', moderatoVersion: '0.1.0' });
}
