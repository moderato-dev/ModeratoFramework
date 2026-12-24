import { useTranslation } from '@moderato-dev/i18n';
import { defineFeature, rootRoute } from '@moderato-dev/shell';
import { PageHeader } from '@moderato-dev/ui-contracts/components';
import { createRoute } from '@tanstack/react-router';

function Home() {
  const { t } = useTranslation('app');
  return <PageHeader title={t('home.title')} description={t('home.body')} />;
}

const homeRoute = createRoute({ getParentRoute: () => rootRoute, path: '/', component: Home });

/** The start page: replace it with the app's own. */
export const homeFeature = defineFeature({ id: 'home', routes: [homeRoute] });
