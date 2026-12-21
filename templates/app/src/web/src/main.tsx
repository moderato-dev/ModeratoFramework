import '@moderato-dev/ui-tailwind/styles.css';
import { startApp } from '@moderato-dev/shell';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { createAppI18n } from './i18n.js';
import { Layout } from './Layout.js';
import { queryClient, router } from './router.js';

await startApp({
  router,
  queryClient,
  components: tailwindComponents,
  layout: Layout,
  i18n: await createAppI18n(), // also the shell's texts and <html lang>
  // Set from the git tag (ADR-0046); another Moderato-App-Version on a response offers a refresh.
  appVersion: import.meta.env.VITE_APP_VERSION,
  //#if (!signIn)
  // --auth none (ADR-0036): no BFF calls, no idle sign-out.
  signIn: false,
  //#endif
});
