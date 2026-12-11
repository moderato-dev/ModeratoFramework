import '@moderato/ui-tailwind/styles.css';
import { startApp } from '@moderato/shell';
import { tailwindComponents } from '@moderato/ui-tailwind';
import { createAppI18n } from './i18n.js';
import { Layout } from './Layout.js';
import { queryClient, router } from './router.js';

await startApp({ router, queryClient, components: tailwindComponents, layout: Layout, i18n: await createAppI18n() });
