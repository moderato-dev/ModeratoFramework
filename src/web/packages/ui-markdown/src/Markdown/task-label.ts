import { createContext } from 'react';

/** The id of the list item whose text names its checkbox. */
export const TaskLabelContext = createContext<string | undefined>(undefined);
