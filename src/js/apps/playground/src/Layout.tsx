import { ColorSchemeSelect, useAuth, useNavigation } from '@moderato-dev/shell';
import { Button, Link, Stack, Text } from '@moderato-dev/ui-contracts';
import type { ReactNode } from 'react';
import { features } from './router.js';

/** The app frame: landmarks, navigation from the features the user may use, colour scheme and sign-out. */
export function Layout({ children }: { children: ReactNode }) {
  const { user, logout } = useAuth();
  const navigation = useNavigation(features);
  return (
    <Stack gap="lg">
      <header>
        <Stack direction="row" justify="between" align="center">
          <nav aria-label="Main">
            <Stack direction="row">
              {navigation.map((item) => (
                <Link key={item.to} to={item.to} variant="standalone">
                  {item.label}
                </Link>
              ))}
            </Stack>
          </nav>
          <Stack direction="row" align="center">
            <ColorSchemeSelect />
            <Text tone="muted">{user.name}</Text>
            <Button size="sm" onPress={logout}>
              Sign out
            </Button>
          </Stack>
        </Stack>
      </header>
      <main>{children}</main>
    </Stack>
  );
}
