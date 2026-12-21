// `pnpm gen:feature` (turbo gen) discovers this file. The questions left are the feature's name and its backend module (the OpenAPI tag); the languages come from languages.json.
import { registerModeratoGenerators } from '@moderato-dev/generators';
import type { PlopTypes } from '@turbo/gen';

export default function generators(plop: PlopTypes.NodePlopAPI): void {
  registerModeratoGenerators(plop, {
    directory: 'src/web-features',
    scope: '@moderatoapp',
    app: 'ModeratoApp',
    moderatoVersion: 'MODERATO_VERSION',
  });
}
