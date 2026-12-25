import { useRouteParams } from '@moderato-dev/shell';
import { platformMailTextRoute } from '../../routes.js';
import { MailTextScreen } from './MailTextScreen.js';

export function PlatformMailTextPage() {
  return <MailTextScreen reach="platform" {...useRouteParams(platformMailTextRoute)} />;
}
