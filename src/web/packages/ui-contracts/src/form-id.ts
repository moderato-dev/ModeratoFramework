import { createContext } from 'react';

/** Gives the fields of one form unique ids, so the error summary can link to them (`<form id>-<name>`). */
export const FormIdContext = createContext<string | null>(null);
