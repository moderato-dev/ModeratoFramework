import { Card, Grid, Link, PageHeader, Text } from '@moderato-dev/ui-contracts/components';
import { createRoute } from '@tanstack/react-router';
import type { FeatureLabel } from '../context.js';
import { useShell } from '../context.js';
import { defineFeature, isGranted, rootRoute, type RequiredPermission } from '../routing.js';
import { shellNamespace } from '../shell-i18n.js';
import { usePermissions } from '../use-auth.js';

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
}

function AdminPage({ parts }: { parts: readonly AdminPart[] }) {
  const { messages, labelOf } = useShell();
  const granted = usePermissions();
  const shown = parts.filter(({ permission }) => isGranted(permission, granted));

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
 * The admin area at `/admin`: one place that lists the screens an admin manages, by the parts the app names, in this
 * order. It builds no screen of its own: each part is the screen that exists (users, roles, settings, applications).
 * The same area serves a tenant and, in a unit, that unit: the address behind the unit is the same, and what the admin
 * sees follows their permissions there. The app decides which parts it lists; without a permitted part the entry
 * disappears from the navigation.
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
      },
    ],
  });
}
