import { addons } from 'storybook/manager-api';
import { create } from 'storybook/theming';
import manifest from '../package.json' with { type: 'json' };

const base = matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light';

addons.setConfig({ theme: create({ base, brandTitle: `Moderato ${manifest.version}` }) });
