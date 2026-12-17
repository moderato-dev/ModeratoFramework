import '@moderato-dev/ui-tailwind/styles.css';
import { startApp } from '@moderato-dev/shell';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { createAppI18n } from './i18n.js';
import { Layout } from './Layout.js';
import { queryClient, router } from './router.js';

//#if (signIn)
await startApp({ router, queryClient, components: tailwindComponents, layout: Layout, i18n: await createAppI18n() });
//#else
// No user sign-in (--auth none, ADR-0036): no BFF calls, no idle sign-out, no user.
await startApp({
  router,
  queryClient,
  components: tailwindComponents,
  layout: Layout,
  i18n: await createAppI18n(),
  signIn: false,
});
//#endif
