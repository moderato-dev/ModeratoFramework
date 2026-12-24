import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * Top of every page: its title, the way back and the actions for the whole page.
 * @keyboard None of its own; breadcrumbs and actions are in the tab order.
 * @a11y `title` is the only `<h1>` of the page; the breadcrumbs are a named navigation, the last one has `aria-current="page"`.
 * @behaviour The last breadcrumb is the page itself and never a link.
 */
export interface PageHeaderProps extends BaseProps {
  /** The page's `h1`. */
  title: string;
  /** One line below the title. */
  description?: string;
  /** Buttons or links for the whole page. */
  actions?: ReactNode;
  /** The way from the start to this page; `to` is the app path of a step. */
  breadcrumbs?: readonly { label: string; to?: string }[];
}
