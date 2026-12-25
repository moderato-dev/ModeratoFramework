import { useUiEnvironment } from '@moderato-dev/ui-contracts';
import type { MouseEvent } from 'react';

const isPlainLeftClick = (e: MouseEvent) =>
  e.button === 0 && !e.metaKey && !e.ctrlKey && !e.shiftKey && !e.altKey;

/** `href` and `onClick` of a native `<a>` to a page of the app: a plain click navigates in the app, any other is the browser's. */
export function useAppLink(to: string) {
  const { navigate, hrefOf } = useUiEnvironment();
  return {
    href: hrefOf(to),
    onClick: (event: MouseEvent) => {
      if (!isPlainLeftClick(event)) {
        return;
      }

      event.preventDefault();
      navigate(to);
    },
  };
}
