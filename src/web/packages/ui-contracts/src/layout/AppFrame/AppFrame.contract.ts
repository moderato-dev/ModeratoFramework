import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * The frame around every page, once per app in its `Layout`: header with navigation, and the page below it. Inside a page: `PageHeader`, `Stack`, `Card`.
 * @keyboard The first Tab shows a "skip to content" link; Enter moves the focus to the page.
 * @a11y The landmarks `<header>`, a named `<nav>` and the only `<main>`: pages render none of them.
 * @behaviour Gives the page its side margins and largest width, so pages set neither. On a narrow screen the header wraps.
 * @behaviour The `<nav>` has the test id `navigation`.
 */
export interface AppFrameProps extends BaseProps {
  /** `Link`s with `variant="standalone"`, from the features the user may use; then a `Breadcrumb`, if the app has one. */
  navigation: ReactNode;
  /** Name of the navigation for a screen reader, e.g. "Main". */
  navigationLabel: string;
  /** On the other side of the header: who is signed in, sign out, colour scheme. */
  actions?: ReactNode;
  /** The page. */
  children: ReactNode;
}
