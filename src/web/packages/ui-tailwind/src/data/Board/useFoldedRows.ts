import { useState } from 'react';

type Ids = ReadonlySet<string>;

const nothing: Ids = new Set();

/** Which rows are folded: kept here, or by the app when it gives them. */
export function useFoldedRows(
  given: Ids | undefined,
  initial: Ids | undefined,
  onChange: ((ids: Ids) => void) | undefined,
) {
  const [own, setOwn] = useState(initial ?? nothing);
  const foldedIds = given ?? own;
  const toggle = (rowId: string): void => {
    const next = new Set(foldedIds);
    if (!next.delete(rowId)) {
      next.add(rowId);
    }
    setOwn(next);
    onChange?.(next);
  };
  return { foldedIds, toggle };
}
