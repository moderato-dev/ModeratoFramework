import { useUiEnvironment } from '@moderato-dev/ui-contracts';
import type { MouseEvent } from 'react';

const isPlainLeftClick = (e: MouseEvent) =>
  e.button === 0 && !e.metaKey && !e.ctrlKey && !e.shiftKey && !e.altKey;

/** `onClick` of a native `<a href={to}>`: a plain click navigates in the app, any other is the browser's. */
export function useLinkClick(to: string) {
  const { navigate } = useUiEnvironment();
  return (event: MouseEvent) => {
    if (!isPlainLeftClick(event)) {
      return;
    }

    event.preventDefault();
    navigate(to);
  };
}
