import { useUiEnvironment, type BoardCard, type BoardMove } from '@moderato-dev/ui-contracts';
import { useMemo, useState } from 'react';
import { isInPlace, isSamePlace, withMove, type BoardPlace } from './board-cards.js';

/** Shows a move at once and keeps it until the app has saved or refused it. */
export function useBoardMoves({
  cards: saved,
  onMove,
  nameOf,
  focusCard,
}: {
  cards: readonly BoardCard[];
  onMove: ((move: BoardMove) => Promise<unknown>) | undefined;
  nameOf: (place: BoardPlace) => string;
  focusCard: (request: { cardId: string; rowId: string | null }) => void;
}) {
  const { messages } = useUiEnvironment();
  const [pending, setPending] = useState<readonly BoardMove[]>([]);
  const [announcement, setAnnouncement] = useState('');
  const cards = useMemo(() => pending.reduce(withMove, saved), [pending, saved]);

  const save = async (move: BoardMove, from: BoardCard): Promise<void> => {
    setPending((moves) => [...moves, move]);
    let isRefused = false;
    try {
      await onMove?.(move);
    } catch {
      // The app shows the error (`problem`).
      isRefused = true;
    }
    const hadFocus =
      document.activeElement?.closest<HTMLElement>('[data-key]')?.dataset['key'] === from.id;
    setPending((moves) => moves.filter((other) => other !== move));
    if (isRefused) {
      const place = {
        columnId: from.columnId,
        rowId: move.rowId === null ? null : (from.rowId ?? null),
      };
      setAnnouncement(messages.board.movedBack(from.label, nameOf(place)));
      if (hadFocus) {
        focusCard({ cardId: from.id, rowId: place.rowId });
      }
    }
  };

  const moveCard = (move: BoardMove): void => {
    const card = cards.find(({ id }) => id === move.cardId);
    if (!card || isSamePlace(cards, move)) {
      return;
    }
    const inPlace = withMove(cards, move).filter((other) => isInPlace(other, move));
    const position = inPlace.findIndex(({ id }) => id === card.id) + 1;
    setAnnouncement(messages.board.moved(card.label, nameOf(move), position, inPlace.length));
    void save(move, card);
  };
  return { cards, moveCard, announcement };
}
