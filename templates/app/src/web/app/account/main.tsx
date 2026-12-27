import '@moderato-dev/ui-tailwind/styles.css';
import '@moderato-dev/ui-tailwind/styles/compact.css'; // the look: compact, warm or vivid
import { startAccount } from '@moderato-dev/account';
//#if (aiClients)
import { connectSteps } from '@moderato-dev/account/connect';
//#endif
import languages from '../../../../languages.json' with { type: 'json' };

// The sign-in pages (/account): their own bundle, with nothing of the app in it (ADR-0069).
await startAccount({
  appName: 'ModeratoApp',
  languages: [languages.base, ...languages.extra],
  //#if (aiClients)
  // The user's consent when an AI client connects.
  steps: connectSteps,
  //#endif
});
