import { useApiMutation, type ApiProblem } from '@moderato-dev/api';
import { useQuery } from '@tanstack/react-query';
import {
  disableUsers,
  enableUsers,
  identityQueries,
  type UserListItem,
} from '../api/generated/identity/index.js';
import { getUserAccess } from '../queries.js';
import { userLabel } from './userLabel.js';

export type SwitchableUser = Pick<
  UserListItem,
  'appUserId' | 'displayName' | 'email' | 'userName' | 'isEnabled'
>;

interface SwitchUsers {
  users: readonly SwitchableUser[];
  isEnabled: boolean;
}

export interface RefusedUserName {
  appUserId: string;
  name: string;
  detail: string;
}

export interface SwitchUsersState {
  canBlock: boolean;
  canUnblock: boolean;
  isPending: boolean;
  error: ApiProblem | null;
  /** The users of the last change that stayed as they were. */
  refused: readonly RefusedUserName[];
  block: (users: readonly SwitchableUser[]) => void;
  unblock: (users: readonly SwitchableUser[]) => void;
}

/** Blocks and unblocks one or several users; `onDone` runs when the server has answered per user. */
export function useSwitchUsers(onDone?: () => void): SwitchUsersState {
  const { data: access } = useQuery(getUserAccess());
  const change = useApiMutation(
    ({ users, isEnabled }: SwitchUsers, init) =>
      (isEnabled ? enableUsers : disableUsers)(
        { appUserIds: users.map((user) => user.appUserId) },
        init,
      ),
    { invalidates: [identityQueries.all()], ...(onDone ? { onSuccess: onDone } : {}) },
  );
  const nameOf = (id: string) =>
    userLabel(change.variables?.users.find((user) => user.appUserId === id) ?? {}) || id;

  return {
    canBlock: access?.canDisable === true,
    canUnblock: access?.canEnable === true,
    isPending: change.isPending,
    error: change.error,
    refused: (change.data?.refused ?? []).map(({ appUserId, detail }) => ({
      appUserId,
      name: nameOf(appUserId),
      detail,
    })),
    block: (users) => {
      change.mutate({ users, isEnabled: false });
    },
    unblock: (users) => {
      change.mutate({ users, isEnabled: true });
    },
  };
}
