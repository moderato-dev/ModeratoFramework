import type { ProblemDetailsBody } from '@moderato-dev/api';
import type { PermissionListResponse, RoleResponse } from '../src/api/generated/identity/index.js';

const role = {
  description: null,
  isDisabled: false,
  isDefault: false,
  isAssignable: true,
  isAssignableToUnits: false,
  isInherited: false,
  users: 3,
  version: 4,
};
export const reader: RoleResponse = {
  ...role,
  role: 'reader',
  name: 'Reader',
  permissions: ['accounts.read'],
  isStatic: true,
};
export const teller: RoleResponse = {
  ...role,
  role: 'teller',
  name: 'Teller',
  description: 'Works at the desk',
  permissions: ['accounts.read'],
  isStatic: false,
};
export const permissions: PermissionListResponse = {
  permissions: [
    { permission: 'accounts.read', isHeld: true },
    { permission: 'accounts.transfers.create', isHeld: true },
    { permission: 'accounts.transfers.approve', isHeld: true },
    { permission: 'audit.read', isHeld: false },
  ],
};

interface RolesBackendOptions {
  hasOwnRoles?: boolean;
  roles?: RoleResponse[];
  /** Users who get a role that becomes default. */
  defaultUsers?: number;
  /** The answer to a write that the server refuses. */
  refusal?: ProblemDetailsBody;
  /** After a write the role answers with a new version, and the list answers later than the role. */
  afterWrite?: { listDelayMs: number };
}

/** The role API; `changes` holds every write as `METHOD path body`, with the If-Match header when there is one. */
export function rolesBackend({
  hasOwnRoles = true,
  roles = [reader, teller],
  defaultUsers = 12,
  afterWrite,
  refusal,
}: RolesBackendOptions = {}) {
  const changes: string[] = [];
  let written = false;
  const fetch = async (request: Request): Promise<Response> => {
    const { pathname } = new URL(request.url);
    const path = pathname.replace(/^.*\/identity/, '');
    if (request.method !== 'GET') {
      const match = request.headers.get('If-Match');
      changes.push(
        `${request.method} ${path} ${await request.text()}${match ? ` if-match ${match}` : ''}`.trim(),
      );
      if (refusal) {
        return Response.json(refusal, { status: refusal.status ?? 400 });
      }
      written = true;
      return new Response(null, { status: 204 });
    }
    if (path === '/roles' && written && afterWrite?.listDelayMs) {
      await new Promise((resolve) => setTimeout(resolve, afterWrite.listDelayMs));
    }
    if (path === '/roles') {
      return Response.json({ hasOwnRoles, roles });
    }
    if (path === '/roles/permissions') {
      return Response.json(permissions);
    }
    if (path.endsWith('/default')) {
      return Response.json({ users: defaultUsers });
    }
    const found = roles.find((item) => path === `/roles/${item.role}`);
    return found
      ? Response.json(written && afterWrite ? { ...found, version: found.version + 1 } : found)
      : new Response(null, { status: 404 });
  };
  return { fetch, changes };
}
