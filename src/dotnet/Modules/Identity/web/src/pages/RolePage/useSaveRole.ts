import { ifMatch, useApiMutation } from '@moderato-dev/api';
import { useNavigate } from '@tanstack/react-router';
import type { RefObject } from 'react';
import {
  createRoleMutation,
  editRoleMutation,
  identityQueries,
  type RoleResponse,
} from '../../api/generated/identity/index.js';

/**
 * Create or edit a role, then reset the form and return to the list. The follow-up is an option of the mutation, not of
 * `mutate()`: the refetch after the save remounts the form (its key holds the version) and drops the `mutate()` callbacks.
 */
export function useSaveRole(
  role: RoleResponse | undefined,
  resetForm: RefObject<(() => void) | null>,
) {
  const navigate = useNavigate();
  const options = {
    invalidates: [identityQueries.all()],
    onSuccess: () => {
      resetForm.current?.();
      void navigate({ to: '/roles' });
    },
  };
  const create = useApiMutation(createRoleMutation(), options);
  const edit = useApiMutation(
    editRoleMutation(role?.role ?? '', role ? ifMatch(role) : {}),
    options,
  );
  return role ? edit : create;
}
