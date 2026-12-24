import { useTranslation } from '@moderato-dev/i18n';
//#if (tenantDb && bff)
import { TenantSwitcher } from '@moderato-dev/module-tenants';
//#endif
//#if (signIn)
import { ColorSchemeSelect, useAuth, useNavigation } from '@moderato-dev/shell';
import { AppFrame, Button, Link, Text } from '@moderato-dev/ui-contracts/components';
//#else
import { ColorSchemeSelect, useNavigation } from '@moderato-dev/shell';
import { AppFrame, Link } from '@moderato-dev/ui-contracts/components';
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
    <AppFrame
      navigationLabel={t('navigation')}
      navigation={navigation.map((item) => (
        <Link
          key={item.to}
          to={item.to}
          variant="standalone"
          testId={`nav${item.to.replaceAll('/', '-')}`}
        >
          {item.labelKey ? i18n.t(item.labelKey, { ns: item.namespace }) : item.label}
        </Link>
      ))}
      actions={
        <>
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
        </>
      }
    >
      {children}
    </AppFrame>
  );
}
