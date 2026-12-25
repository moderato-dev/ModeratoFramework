import { useListSearch } from '@moderato-dev/shell';
import { ApplicationsScreen } from '../../components/ApplicationsScreen.js';
import { platformApplicationsRoute } from '../../routes.js';

export function PlatformApplicationsPage() {
  return <ApplicationsScreen reach="platform" list={useListSearch(platformApplicationsRoute)} />;
}
