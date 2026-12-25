import type { Translation } from '@moderato-dev/i18n';
import { z } from 'zod/mini';
import type { AssignableRoleItem } from '../../api/generated/identity/index.js';

/** A role and where it counts; no unit is everywhere, for a role that can be given there. */
export const giveRoleSchema = (
  t: Translation<'identity'>['t'],
  roles: readonly AssignableRoleItem[],
) =>
  z
    .object({
      role: z.string(t('give.roleRequired')),
      unitId: z.nullable(z.string()),
    })
    .check(
      z.refine(
        ({ role, unitId }) =>
          unitId !== null || roles.find((item) => item.role === role)?.isAssignable !== false,
        { path: ['unitId'], error: t('give.unitRequired') },
      ),
    );
