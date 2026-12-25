import type { AsyncRouteComponent } from '@tanstack/react-router';
import type { FeatureLabel } from '../context.js';
import type { RequiredPermission } from '../routing.js';

/** A part of a settings place: one module's own form. The module exports it, the app lists it. */
export interface SettingsSection extends FeatureLabel {
  /** Last part of its address: `/settings/<id>`. */
  id: string;
  /** One line in the list: what the admin finds there. */
  description?: Omit<FeatureLabel, 'namespace'>;
  /** Who sees and opens it: the permission of the module's settings endpoints. */
  permission: RequiredPermission;
  /** `lazyPage(() => import('./settings/OrderSettingsSection.js'), 'OrderSettingsSection')`. */
  component: AsyncRouteComponent<object>;
}

/** One settings place. */
export interface SettingsPlace {
  /** Its address. */
  to: string;
  title: 'title' | 'platformTitle';
  /** In the order of the list. */
  sections: readonly SettingsSection[];
}
