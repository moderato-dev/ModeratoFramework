import { useEffect, useRef, useState } from 'react';

/** Moves the focus to a card that got another place; to the button of its row when that is folded. */
export function useCardFocus() {
  const boardRef = useRef<HTMLDivElement>(null);
  const [request, setRequest] = useState<{ cardId: string; rowId: string | null }>();
  useEffect(() => {
    if (!request) {
      return;
    }
    // Two frames later: first a closing menu and the cell the card left each move the focus.
    let frame = requestAnimationFrame(() => {
      frame = requestAnimationFrame(focus);
    });
    const focus = () => {
      const items = [
        ...(boardRef.current?.querySelectorAll<HTMLElement>('[data-key], [data-row]') ?? []),
      ];
      const target =
        items.find(({ dataset }) => dataset['key'] === request.cardId) ??
        items.find(({ dataset }) => dataset['row'] === request.rowId);
      if (!target?.contains(document.activeElement)) {
        target?.focus();
      }
    };
    return () => {
      cancelAnimationFrame(frame);
    };
  }, [request]);
  return { boardRef, setRequest };
}
