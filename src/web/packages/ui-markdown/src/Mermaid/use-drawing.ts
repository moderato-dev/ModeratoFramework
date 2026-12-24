import { useEffect, useId, useState } from 'react';
import type { Drawing } from './draw.js';
import { useIsDark } from './use-is-dark.js';

/** The diagram as SVG, once Mermaid is loaded; nothing before that or when the source is no valid diagram. */
export function useDrawing(source: string): Drawing | undefined {
  const id = useId();
  const isDark = useIsDark();
  const [drawn, setDrawn] = useState<{ source: string; drawing: Drawing }>();

  useEffect(() => {
    let isCurrent = true;
    void import('./draw.js')
      .then(({ draw }) => draw(id, source, isDark))
      .then((drawing) => {
        if (isCurrent) {
          setDrawn({ source, drawing });
        }
      })
      .catch(() => undefined); // no valid diagram, or not loaded: the source stays
    return () => {
      isCurrent = false;
    };
  }, [id, source, isDark]);

  return drawn?.source === source ? drawn.drawing : undefined;
}
