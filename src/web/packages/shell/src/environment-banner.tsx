import { Alert } from '@moderato-dev/ui-contracts/components';
import { useEffect, useSyncExternalStore } from 'react';
import { useShell } from './context.js';
import {
  environmentBannerOf,
  type EnvironmentBannerOptions,
  type EnvironmentWatch,
} from './environment.js';

// `[ACC] ` before the document title while mounted, also after a page sets its own title.
function useDocumentTitlePrefix(label: string | undefined): void {
  useEffect(() => {
    if (!label) {
      return;
    }
    const prefix = `[${label}] `;
    const apply = () => {
      if (!document.title.startsWith(prefix)) {
        document.title = prefix + document.title;
      }
    };
    apply();
    const observer = new MutationObserver(apply);
    observer.observe(document.head, { childList: true, subtree: true, characterData: true });
    return () => {
      observer.disconnect();
      if (document.title.startsWith(prefix)) {
        document.title = document.title.slice(prefix.length);
      }
    };
  }, [label]);
}

/**
 * Names a non-production environment above every page (ADR-0054): the label (`ACC`) as title, the translated text, the tone of
 * the host's configuration or the app's rule. A polite status, never interrupting. Also prefixes the document title.
 */
export function EnvironmentBanner({
  watch,
  options,
}: {
  watch: EnvironmentWatch;
  options?: EnvironmentBannerOptions | false | undefined;
}) {
  const environment = useSyncExternalStore(watch.subscribe, watch.current);
  const text = useShell().messages.environment;
  const banner = environmentBannerOf(environment, options);
  useDocumentTitlePrefix(banner?.label);
  if (!banner) {
    return null;
  }
  return (
    <Alert testId="environment-banner" tone={banner.tone} title={banner.label} live="polite">
      {text.body(banner.name)}
    </Alert>
  );
}
