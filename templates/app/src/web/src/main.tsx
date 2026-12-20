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
  // The version of this build (the pipeline sets VITE_APP_VERSION from the git tag, ADR-0046): when an API response carries another
  // Moderato-App-Version, the shell offers a refresh. A PWA also passes refreshApp (activate the waiting service worker, then reload).
  appVersion: import.meta.env.VITE_APP_VERSION,
  //#if (!signIn)
  // No user sign-in (--auth none, ADR-0036): no BFF calls, no idle sign-out, no user.
  signIn: false,
  //#endif
});
