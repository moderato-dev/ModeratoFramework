import { useRouteParams } from '@moderato-dev/shell';
import { platformTemplateTextRoute } from '../../routes.js';
import { TemplateTextScreen } from './TemplateTextScreen.js';

export function PlatformTemplateTextPage() {
  return <TemplateTextScreen reach="platform" {...useRouteParams(platformTemplateTextRoute)} />;
}
