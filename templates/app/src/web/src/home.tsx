import { useTranslation } from '@moderato-dev/i18n';
//#if (tenantDb && bff)
import { TenantChooser } from '@moderato-dev/module-tenants';
//#endif
import { defineFeature, rootRoute } from '@moderato-dev/shell';
import { PageHeader } from '@moderato-dev/ui-contracts/components';
import { createRoute } from '@tanstack/react-router';

function Home() {
  const { t } = useTranslation('app');
  //#if (tenantDb && bff)
  return (
    <TenantChooser>
      <PageHeader title={t('home.title')} description={t('home.body')} />
    </TenantChooser>
  );
  //#else
  return <PageHeader title={t('home.title')} description={t('home.body')} />;
  //#endif
}

const homeRoute = createRoute({ getParentRoute: () => rootRoute, path: '/', component: Home });

/** The start page: replace it with the app's own. */
export const homeFeature = defineFeature({ id: 'home', routes: [homeRoute] });
