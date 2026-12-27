import '@moderato-dev/ui-tailwind/styles.css';
import '@moderato-dev/ui-tailwind/styles/compact.css'; // the look: compact, warm or vivid
import { startAccount } from '@moderato-dev/account';
import { connectSteps } from '@moderato-dev/account/connect';
import languages from '../../../../languages.json' with { type: 'json' };

// The sign-in pages (/account): their own bundle, with nothing of the app in it (ADR-0069).
await startAccount({
  appName: 'Ticketing',
  languages: [languages.base, ...languages.extra],
  // The user's consent when an AI client connects.
  steps: connectSteps,
});
