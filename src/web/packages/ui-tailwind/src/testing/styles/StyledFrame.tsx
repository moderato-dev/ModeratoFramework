import { AppFrame, Button, Link, Text } from '@moderato-dev/ui-contracts/components';
import type { ReactNode } from 'react';

/** The frame of the sample app in one of the ready-made styles. */
export function StyledFrame({ css, children }: { css: string; children: ReactNode }) {
  return (
    <>
      <style>{css}</style>
      <AppFrame
        navigationLabel="Main"
        navigation={
          <>
            <Link to="/" variant="standalone">
              Ticketing
            </Link>
            <Link to="/orders" variant="standalone">
              My orders
            </Link>
            <Link to="/performances" variant="standalone">
              Performances
            </Link>
          </>
        }
        actions={
          <>
            <Text weight="bold">Kim Peeters</Text>
            <Text tone="muted">city-theatre</Text>
            <Button size="sm">Sign out</Button>
          </>
        }
      >
        {children}
      </AppFrame>
    </>
  );
}
