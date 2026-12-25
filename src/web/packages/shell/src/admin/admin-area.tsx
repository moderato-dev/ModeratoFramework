import { Card, Grid, Link, PageHeader, Text } from '@moderato-dev/ui-contracts/components';
import { createRoute } from '@tanstack/react-router';
import type { FeatureLabel } from '../context.js';
import { useShell } from '../context.js';
import {
  defineFeature,
  isGranted,
  rootRoute,
  useAllowed,
  type RequiredPermission,
} from '../routing.js';
import { shellNamespace } from '../shell-i18n.js';

/** One part of an admin area: a screen that exists (users, roles, settings, applications) and that the admin has the right for. */
export interface AdminPart extends FeatureLabel {
  /** Stable name, for test ids. */
  id: string;
  /** Where the part is: an app path such as `/users`. Under a unit it is that unit's page. */
  to: string;
  /** One line under the title: what the admin does there. */
  description?: Omit<FeatureLabel, 'namespace'>;
  /** Who sees it: the permission of the screen itself. The screen refuses the rest on a direct link. */
  permission: RequiredPermission;
  /** Asked once when `permission` says no: for a right the admin has on this unit only, which their permissions do not tell. */
  isAllowed?: () => Promise<boolean>;
}

function AdminPage({ parts }: { parts: readonly AdminPart[] }) {
  const { messages, labelOf } = useShell();
  const shown = useAllowed(parts);

  return (
    <>
      <PageHeader title={messages.admin.title} />
      {shown.length === 0 ? (
        <Text tone="muted" testId="admin-empty">
          {messages.admin.empty}
        </Text>
      ) : (
        <Grid testId="admin">
          {shown.map(({ id, to, description, ...label }) => (
            <Card key={id} title={labelOf(label)} testId={`admin-${id}`}>
              {description ? (
                <Text tone="muted">
                  {labelOf({
                    ...description,
                    ...(label.namespace ? { namespace: label.namespace } : {}),
                  })}
                </Text>
              ) : null}
              <Link to={to} variant="standalone" testId={`admin-${id}-open`}>
                {messages.admin.open}
              </Link>
            </Card>
          ))}
        </Grid>
      )}
    </>
  );
}

/**
 * The admin area at `/admin`: lists the screens an admin may open, as the app names them. The same area serves a tenant
 * and, behind a unit's address, that unit. No permitted part: no navigation entry.
 */
export function adminArea(parts: readonly AdminPart[]) {
  return defineFeature({
    id: 'admin',
    routes: [
      createRoute({
        getParentRoute: () => rootRoute,
        path: 'admin',
        component: () => <AdminPage parts={parts} />,
      }),
    ],
    navigation: [
      {
        label: 'Administration',
        labelKey: 'admin.title',
        namespace: shellNamespace,
        to: '/admin',
        permission: (granted: ReadonlySet<string>) =>
          parts.some(({ permission }) => isGranted(permission, granted)),
        isAllowed: async () => {
          const answers = await Promise.all(
            parts.map(({ isAllowed }) => isAllowed?.() ?? Promise.resolve(false)),
          );
          return answers.some(Boolean);
        },
      },
    ],
  });
}
