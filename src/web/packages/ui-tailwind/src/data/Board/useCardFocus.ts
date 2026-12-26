import { useEffect, useRef, useState } from 'react';

// A closing menu and the cell the card left each move the focus too, on a slow machine some frames later.
const FRAMES_BEFORE = 2;
const FRAMES_HELD = 10;

/** Moves the focus to a card that got another place; to the button of its row when that is folded. */
export function useCardFocus() {
  const boardRef = useRef<HTMLDivElement>(null);
  const [request, setRequest] = useState<{ cardId: string; rowId: string | null }>();
  useEffect(() => {
    if (!request) {
      return;
    }
    let frame = 0;
    let count = 0;
    const stop = () => {
      cancelAnimationFrame(frame);
      document.removeEventListener('keydown', stop, true);
      document.removeEventListener('pointerdown', stop, true);
    };
    const next = () => {
      count += 1;
      if (count >= FRAMES_BEFORE) {
        focus();
      }
      if (count < FRAMES_BEFORE + FRAMES_HELD) {
        frame = requestAnimationFrame(next);
      } else {
        stop();
      }
    };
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
    frame = requestAnimationFrame(next);
    document.addEventListener('keydown', stop, true);
    document.addEventListener('pointerdown', stop, true);
    return stop;
  }, [request]);
  return { boardRef, setRequest };
}
