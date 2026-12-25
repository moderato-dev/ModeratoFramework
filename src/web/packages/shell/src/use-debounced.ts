import { useEffect, useState } from 'react';

const delayMs = 300;

/** A search text once the user stops typing (300 ms), for the query of a `Combobox`. */
export function useDebounced(value: string): string {
  const [settled, setSettled] = useState(value);
  useEffect(() => {
    const timer = setTimeout(() => {
      setSettled(value);
    }, delayMs);
    return () => {
      clearTimeout(timer);
    };
  }, [value]);
  return settled;
}
