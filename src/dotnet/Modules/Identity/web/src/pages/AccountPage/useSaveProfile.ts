import { ifMatch, useApiMutation } from '@moderato-dev/api';
import { userQueryKey } from '@moderato-dev/shell';
import {
  identityQueries,
  saveOwnProfile,
  type OwnAccountResponse,
} from '../../api/generated/identity/index.js';

export interface ProfileValues {
  name: string;
  language: string | null;
  timeZone: string;
  fields: Record<string, string>;
}

/** Saves the own profile; the user of `/bff/user` (language, name) follows the save. */
export const useSaveProfile = (account: OwnAccountResponse) =>
  useApiMutation(
    ({ timeZone, ...values }: ProfileValues, init) =>
      saveOwnProfile({ ...values, timeZone: timeZone || null }, { ...ifMatch(account), ...init }),
    { invalidates: [identityQueries.all(), userQueryKey] },
  );
