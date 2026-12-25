import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';
import type { InvitationChoicesResponse } from '../../api/generated/identity/index.js';

/** The roles have one place: a unit, or everywhere when the administrator and every role can. */
export const inviteSchema = (
  t: Translation<'identity'>['t'],
  { roles: choices, isEverywhere }: InvitationChoicesResponse,
) => {
  const canBe = (roles: readonly string[], where: 'isAssignable' | 'isAssignableToUnits') =>
    choices.every((choice) => !roles.includes(choice.role) || choice[where]);
  return z
    .object({
      email: z.string().check(z.trim(), z.email(t('invite.emailRequired'))),
      roles: z.array(z.string()),
      unitId: z.nullable(z.string()),
    })
    .check(
      z.refine(({ roles }) => isEverywhere || roles.length > 0, {
        path: ['roles'],
        error: t('invite.roleRequired'),
      }),
      z.refine(
        ({ roles }) =>
          (isEverywhere && canBe(roles, 'isAssignable')) || canBe(roles, 'isAssignableToUnits'),
        { path: ['roles'], error: t('invite.rolesConflict') },
      ),
      z.refine(
        ({ roles, unitId }) =>
          unitId !== null ||
          roles.length === 0 ||
          (isEverywhere && canBe(roles, 'isAssignable')) ||
          !canBe(roles, 'isAssignableToUnits'), // no unit helps: the error is at the roles
        { path: ['unitId'], error: t('give.unitRequired') },
      ),
    );
};
