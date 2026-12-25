import { useApiMutation } from '@moderato-dev/api';
import type { MailTextResponse } from '../../api/generated/mail-templates/index.js';
import { mailTextsApi, type Reach } from '../../lib/reach.js';

/** Preview and test mail of the text in the form; both save nothing, so nothing is loaded again. */
export function useTryMailText(reach: Reach, { mailType, language }: MailTextResponse) {
  const api = mailTextsApi[reach];
  return {
    preview: useApiMutation(api.preview(mailType, language), { invalidates: [] }),
    test: useApiMutation(api.sendTest(mailType, language), { invalidates: [] }),
  };
}
