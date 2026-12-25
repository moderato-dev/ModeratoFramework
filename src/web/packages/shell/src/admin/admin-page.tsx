import { Card, Grid, Link, PageHeader, Text } from '@moderato-dev/ui-contracts/components';
import { useShell } from '../context.js';
import { useAllowed } from '../routing.js';
import type { AdminPart } from './admin-area.js';

/** The list of the parts the admin may open. */
export function AdminPage({ parts }: { parts: readonly AdminPart[] }) {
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
