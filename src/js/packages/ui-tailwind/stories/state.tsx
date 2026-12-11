import { useState, type ReactElement } from 'react';

/** Keeps a controlled component's value in story state, so stories are interactive. */
export function Controlled<T>({
  initial,
  children,
}: {
  initial: T;
  children: (value: T, setValue: (value: T) => void) => ReactElement;
}) {
  const [value, setValue] = useState(initial);
  return children(value, setValue);
}
