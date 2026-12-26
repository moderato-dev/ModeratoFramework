import { useApiMutation } from '@moderato-dev/api';
import type { TemplateTextResponse } from '../../api/generated/notification-templates/index.js';
import { templateTextsApi, type Reach } from '../../lib/reach.js';

/** Preview of the text in the form; it saves nothing, so nothing is loaded again. */
export function useTryTemplateText(
  reach: Reach,
  { typeKey, channel, language }: TemplateTextResponse,
) {
  const api = templateTextsApi[reach];
  return {
    preview: useApiMutation(api.preview(typeKey, channel, language), { invalidates: [] }),
  };
}
