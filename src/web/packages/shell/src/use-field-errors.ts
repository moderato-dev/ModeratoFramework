import { isApiProblem } from '@moderato-dev/api';
import { useMessageKeyFormatter } from '@moderato-dev/i18n';
import { useMemo } from 'react';

/** Field name in the form (`zones[1].name`) → the server's message for it. */
export type ServerFieldErrors = Readonly<Record<string, string>>;

/**
 * What the server said about each field in a failed save: `const serverErrors = useFieldErrors(save.error)`, then
 * `bindField(field, serverErrors)` on every field. In the user's language (`messageKey`), else the backend's `detail`;
 * empty again on the next save.
 */
export function useFieldErrors(error: unknown): ServerFieldErrors {
  const formatKey = useMessageKeyFormatter();
  return useMemo(
    () =>
      Object.fromEntries(
        Object.entries(isApiProblem(error) ? error.fieldErrors : {}).map(
          ([field, { messageKey, parameters, detail }]) => [
            field,
            (messageKey && formatKey(messageKey, parameters)) || detail,
          ],
        ),
      ),
    [error, formatKey],
  );
}
