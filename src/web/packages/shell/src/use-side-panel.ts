import type { SidePanelProps } from '@moderato-dev/ui-contracts';
import { useNavigate, useSearch } from '@tanstack/react-router';

export interface SidePanelState {
  /** What the panel shows, from the URL; `undefined` while it is closed. */
  id: string | undefined;
  /** Opens the panel for a record, or shows another one: `<Table onRowAction={hall.open} />`. */
  open: (id: string) => void;
  /** Spread on `<SidePanel>`. */
  panel: Pick<SidePanelProps, 'isOpen' | 'onOpenChange'>;
}

/**
 * The open panel in the URL (`?hall=42`): a link opens it, Back closes it. Keeps every other search param.
 * A route with its own strict search schema must list `param`; `listSearch` lets it through.
 */
export function useSidePanel(param: string): SidePanelState {
  const search: Record<string, unknown> = useSearch({ strict: false });
  const navigate = useNavigate();
  const value = search[param];
  // The router reads `?hall=42` as a number.
  const id =
    (typeof value === 'string' && value) || typeof value === 'number' ? String(value) : undefined;
  const show = (next: string | undefined): void => {
    void navigate({
      to: '.',
      search: (prev: Record<string, unknown>) => ({ ...prev, [param]: next }),
      // Else the router scrolls to the top, away from the row that opened the panel.
      resetScroll: false,
    } as never);
  };
  return {
    id,
    open: show,
    panel: {
      isOpen: id !== undefined,
      onOpenChange: (isOpen) => {
        if (!isOpen) {
          show(undefined);
        }
      },
    },
  };
}
