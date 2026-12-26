import '@moderato-dev/ui-tailwind/styles.css';
import '@moderato-dev/ui-tailwind/styles/compact.css'; // the look: compact, warm or vivid
import { startApp } from '@moderato-dev/shell';
import { createAppI18n } from './i18n.js';
import { Layout } from './Layout.js';
import { queryClient, router } from './router.js';

await startApp({
  router,
  queryClient,
  layout: Layout,
  i18n: await createAppI18n(), // also the shell's texts and <html lang>
  // Set from the git tag (ADR-0046); another Moderato-App-Version on a response offers a refresh.
  appVersion: import.meta.env.VITE_APP_VERSION,
  //#if (!signIn)
  // --auth none (ADR-0036): no BFF calls, no idle sign-out.
  signIn: false,
  //#endif
});
