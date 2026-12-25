import { ColorSchemeSelect, useAuth, useNavigation } from '@moderato-dev/shell';
import { AppFrame, Button, Link, Text } from '@moderato-dev/ui-contracts/components';
import type { ReactNode } from 'react';
import { features } from './router.js';

/** The app frame: landmarks, navigation from the features the user may use, colour scheme and sign-out. */
export function Layout({ children }: { children: ReactNode }) {
  const { user, logout } = useAuth();
  const navigation = useNavigation(features);
  return (
    <AppFrame
      navigationLabel="Main"
      navigation={navigation.map((item) => (
        <Link
          key={item.to}
          to={item.to}
          variant="standalone"
          testId={`nav${item.to.replaceAll('/', '-')}`}
        >
          {item.label}
        </Link>
      ))}
      actions={
        <>
          <ColorSchemeSelect />
          <Text tone="muted" testId="user-name">
            {user.name}
          </Text>
          <Button size="sm" onPress={logout} testId="sign-out">
            Sign out
          </Button>
        </>
      }
    >
      {children}
    </AppFrame>
  );
}
