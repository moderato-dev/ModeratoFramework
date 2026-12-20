import '@moderato-dev/ui-tailwind/styles.css';
import { startApp } from '@moderato-dev/shell';
import { tailwindComponents } from '@moderato-dev/ui-tailwind';
import { createAppI18n } from './i18n.js';
import { Layout } from './Layout.js';
import { queryClient, router } from './router.js';

const i18n = await createAppI18n();
const t = (
  key:
    //#if (signIn)
    | 'sessionExpired.title'
    | 'sessionExpired.body'
    | 'sessionExpired.signIn'
    //#endif
    | 'newVersion.title'
    | 'newVersion.body'
    | 'newVersion.refresh',
) => i18n.t(key, { ns: 'app' });

await startApp({
  router,
  queryClient,
  components: tailwindComponents,
  layout: Layout,
  i18n,
  // The version of this build (the pipeline sets VITE_APP_VERSION from the git tag, ADR-0046): when an API response carries another
  // Moderato-App-Version, the shell offers a refresh. A PWA also passes refreshApp (activate the waiting service worker, then reload).
  appVersion: import.meta.env.VITE_APP_VERSION,
  messages: {
    shell: {
      newVersion: { title: t('newVersion.title'), body: t('newVersion.body'), refresh: t('newVersion.refresh') },
      //#if (signIn)
      sessionExpired: {
        title: t('sessionExpired.title'),
        body: t('sessionExpired.body'),
        signIn: t('sessionExpired.signIn'),
      },
      //#endif
    },
  },
  //#if (!signIn)
  // No user sign-in (--auth none, ADR-0036): no BFF calls, no idle sign-out, no user.
  signIn: false,
  //#endif
});
