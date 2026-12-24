import type { ReactNode } from 'react';
import type { BaseProps } from '../../base.js';

/**
 * What a status means to the user, whatever it is called in the domain: `draft` not final yet · `waiting` for someone or
 * something · `running` now · `active` usable now · `done` ended well · `attention` somebody must act · `failed` ended
 * badly · `inactive` no longer in use.
 */
export type StatusKind =
  'draft' | 'waiting' | 'running' | 'active' | 'done' | 'attention' | 'failed' | 'inactive';

/**
 * The status of a record (order, user, document), with the same colour and icon for the same meaning in the whole app. A category or a count: `Badge`.
 * @keyboard None: not interactive.
 * @a11y Plain text; the icon is hidden from screen readers and the text carries the meaning.
 * @behaviour The adapter picks colour and icon by `kind`; a feature keeps one map from its domain states to a `StatusKind`.
 * @behaviour A change is not announced.
 */
export interface StatusBadgeProps extends BaseProps {
  /** What the status means; decides colour and icon. */
  kind: StatusKind;
  /** The translated name of the status: one or two words. */
  children: ReactNode;
}
