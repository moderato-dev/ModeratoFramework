// `pnpm gen:feature` (turbo gen) discovers this file. The only question left is the feature's name; the languages come from languages.json.
import { registerModeratoGenerators } from '@moderato-dev/generators';
import type { PlopTypes } from '@turbo/gen';

export default function generators(plop: PlopTypes.NodePlopAPI): void {
  registerModeratoGenerators(plop, { directory: 'src/js/features', scope: '@moderatoapp', app: 'ModeratoApp', moderatoVersion: 'MODERATO_VERSION' });
}
