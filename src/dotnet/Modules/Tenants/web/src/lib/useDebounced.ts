import { useEffect, useState } from 'react';

const delayMs = 300;

/** The value once the user stops typing. */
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
