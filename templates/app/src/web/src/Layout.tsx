import { useTranslation } from '@moderato-dev/i18n';
//#if (tenantDb && bff)
import { TenantSwitcher } from '@moderato-dev/module-tenants';
//#endif
//#if (signIn)
import { ColorSchemeSelect, useAuth, useNavigation } from '@moderato-dev/shell';
import { Button, Link, Stack, Text } from '@moderato-dev/ui-contracts/components';
//#else
import { ColorSchemeSelect, useNavigation } from '@moderato-dev/shell';
import { Link, Stack } from '@moderato-dev/ui-contracts/components';
//#endif
import type { ReactNode } from 'react';
import { features } from './features.js';

export function Layout({ children }: { children: ReactNode }) {
  const { t, i18n } = useTranslation('app');
  //#if (signIn)
  const { user, logout } = useAuth();
  //#endif
  const navigation = useNavigation(features);
  return (
    <Stack gap="lg">
      <header>
        <Stack direction="row" justify="between" align="center" wrap>
          <nav aria-label={t('navigation')} data-testid="navigation">
            <Stack direction="row" wrap>
              {navigation.map((item) => (
                <Link
                  key={item.to}
                  to={item.to}
                  variant="standalone"
                  testId={`nav${item.to.replaceAll('/', '-')}`}
                >
                  {item.labelKey ? i18n.t(item.labelKey, { ns: item.namespace }) : item.label}
                </Link>
              ))}
            </Stack>
          </nav>
          <Stack direction="row" align="center" wrap>
            <ColorSchemeSelect />
            {/*#if (tenantDb && bff) */}
            <TenantSwitcher />
            {/*#endif */}
            {/*#if (signIn) */}
            <Text tone="muted" testId="user-name">
              {user.name}
            </Text>
            <Button size="sm" onPress={logout} testId="sign-out">
              {t('signOut')}
            </Button>
            {/*#endif */}
          </Stack>
        </Stack>
      </header>
      <main>{children}</main>
    </Stack>
  );
}
