import type { LastSignIn } from '../api/generated/identity/index.js';

export const userStatuses = ['active', 'blocked'] as const;
export type UserStatus = (typeof userStatuses)[number];

/** The filters of the screen, as they are in its URL. */
export interface UserFilters {
  q?: string;
  status?: UserStatus | undefined;
  role?: string | undefined;
  lastSignIn?: LastSignIn | undefined;
}
