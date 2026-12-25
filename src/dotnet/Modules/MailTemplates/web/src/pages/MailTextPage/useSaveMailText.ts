import { ifMatch, useApiMutation } from '@moderato-dev/api';
import type { RefObject } from 'react';
import {
  mailTemplatesQueries,
  type MailTextResponse,
} from '../../api/generated/mail-templates/index.js';
import { mailTextsApi, type Reach } from '../../lib/reach.js';

/**
 * Save the text, or go back to the original. The form is reset in an option of the mutation, not of `mutate()`: the
 * refetch after the save remounts the editor (its key holds the version) and drops the `mutate()` callbacks.
 */
export function useSaveMailText(
  reach: Reach,
  text: MailTextResponse,
  resetForm: RefObject<(() => void) | null>,
) {
  const api = mailTextsApi[reach];
  const options = {
    invalidates: [mailTemplatesQueries.all()],
    onSuccess: () => {
      resetForm.current?.();
    },
  };
  const { mailType, language } = text;
  return {
    change: useApiMutation(api.change(mailType, language, ifMatch(text)), options),
    reset: useApiMutation(api.reset(mailType, language, ifMatch(text)), options),
  };
}
