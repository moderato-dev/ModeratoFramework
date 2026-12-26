import { ifMatch, useApiMutation } from '@moderato-dev/api';
import type { RefObject } from 'react';
import {
  notificationTemplatesQueries,
  type TemplateTextResponse,
} from '../../api/generated/notification-templates/index.js';
import { templateTextsApi, type Reach } from '../../lib/reach.js';

/**
 * Save the text, or go back to the original. The form is reset in an option of the mutation, not of `mutate()`: the
 * refetch after the save remounts the editor (its key holds the version) and drops the `mutate()` callbacks.
 */
export function useSaveTemplateText(
  reach: Reach,
  text: TemplateTextResponse,
  resetForm: RefObject<(() => void) | null>,
) {
  const api = templateTextsApi[reach];
  const options = {
    invalidates: [notificationTemplatesQueries.all()],
    onSuccess: () => {
      resetForm.current?.();
    },
  };
  const { typeKey, channel, language } = text;
  return {
    change: useApiMutation(api.change(typeKey, channel, language, ifMatch(text)), options),
    reset: useApiMutation(api.reset(typeKey, channel, language, ifMatch(text)), options),
  };
}
