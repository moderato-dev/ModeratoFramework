import { useTranslation } from '@moderato-dev/i18n';
import { ColorSchemeSelect, useAuth, useNavigation } from '@moderato-dev/shell';
import { Button, Link, Stack, Text } from '@moderato-dev/ui-contracts';
import type { ReactNode } from 'react';
import { features } from './features.js';

/** The app frame: landmarks, navigation from the features the user may use, colour scheme and sign-out. */
export function Layout({ children }: { children: ReactNode }) {
  const { t, i18n } = useTranslation('app');
  const { user, logout } = useAuth();
  const navigation = useNavigation(features);
  return (
    <Stack gap="lg">
      <header>
        <Stack direction="row" justify="between" align="center">
          <nav aria-label={t('navigation')}>
            <Stack direction="row">
              {navigation.map((item) => (
                <Link key={item.to} to={item.to} variant="standalone">
                  {item.labelKey ? i18n.t(item.labelKey, { ns: item.namespace }) : item.label}
                </Link>
              ))}
            </Stack>
          </nav>
          <Stack direction="row" align="center">
            <ColorSchemeSelect />
            <Text tone="muted">{user.name}</Text>
            <Button size="sm" onPress={logout}>
              {t('signOut')}
            </Button>
          </Stack>
        </Stack>
      </header>
      <main>{children}</main>
    </Stack>
  );
}
