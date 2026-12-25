import type { BaseProps } from '../../base.js';

/** One level of the breadcrumb. */
export interface BreadcrumbLevel {
  /** Unique in the breadcrumb; given to `onSearch` and `onSelect`. */
  id: string;
  /** Name of the thing on this level: "Studio". */
  label: string;
  /** What the level is: "Project". Screen readers hear it; it also names the list. */
  kind: string;
  /** A short state after the name: "Archived". */
  status?: string;
  /** Opens this page instead of a list. Leave out for a level with a list. */
  href?: string;
}

/** One place to jump to. */
export interface BreadcrumbOption {
  /** Unique in the list; given to `onSelect`. */
  id: string;
  /** Text in the list. */
  label: string;
}

/**
 * Shows where the user is, highest level first, and jumps to a sibling on any level: an organisation, a project. The app decides the levels.
 * @keyboard Enter or Space opens the list of a level; typing searches; Up and Down move; Enter jumps; Escape clears the search text, then closes the list without a jump.
 * @a11y A named navigation with a list; the last level has `aria-current`. Each button says its kind and name; the active choice is announced while the focus stays in the search field.
 * @behaviour The first and the last level always show; the ones in between when there is room, else behind a button with three dots.
 * @behaviour Takes the room that is left in a row, at least 16rem: put it last in the `navigation` of `AppFrame`, where it gets its own line on a phone.
 * @behaviour One list is open at a time. `onSearch` runs when it opens (with an empty text) and while the user types: load `options` on the server.
 * @behaviour The parts get the test id with `-<level>`, `-<level>-search`, `-<level>-option-<option>` and `-more` behind it.
 */
export interface BreadcrumbProps extends BaseProps {
  /** The levels, highest first. */
  levels: readonly BreadcrumbLevel[];
  /** The choices of the open list. */
  options?: readonly BreadcrumbOption[];
  /** `id` of the option that is the current one of the open level. */
  selectedId?: string;
  /** A list opened, or its search text changed. */
  onSearch?: (levelId: string, search: string) => void;
  /** The user chose an option; gets the level and the `id` of the option. */
  onSelect?: (levelId: string, optionId: string) => void;
  /** The choices are being loaded. @defaultValue `false` */
  isLoading?: boolean;
  /** There are more choices than shown: the list asks to search. @defaultValue `false` */
  hasMore?: boolean;
  /** Why the choices could not be loaded; shown in the list. */
  error?: string;
}
