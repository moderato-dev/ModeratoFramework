import '@moderato-dev/ui-tailwind/styles.css';
import { startAccount } from '@moderato-dev/account';
import languages from '../../../languages.json' with { type: 'json' };

// The sign-in pages (/account): their own bundle, with nothing of the app in it (ADR-0069).
await startAccount({
  appName: 'ModeratoApp',
  languages: [languages.base, ...languages.extra],
});
