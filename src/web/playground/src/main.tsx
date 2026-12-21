import '@moderato-dev/ui-tailwind/styles.css';
import { startApp } from '@moderato-dev/shell';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { createAppI18n } from './i18n.js';
import { Layout } from './Layout.js';
import { queryClient, router } from './router.js';

// Development without a backend: MSW answers the BFF and API in the browser (left out of production builds).
if (import.meta.env.DEV) {
  const { network } = await import('virtual:msw');
  const { handlers } = await import('./mocks/handlers.js');
  network.configure({ handlers });
  await network.enable();
}

await startApp({
  router,
  queryClient,
  components: tailwindComponents,
  layout: Layout,
  i18n: await createAppI18n(),
});
