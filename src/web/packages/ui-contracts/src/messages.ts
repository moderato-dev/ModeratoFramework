import { defaultBoardMessages, type BoardMessages } from './board-messages.js';

/** Texts the adapter's components render themselves. The shell supplies translations; English is the default. */
export interface UiMessages {
  appFrame: { skipToContent: string };
  button: { pending: string };
  dialog: { close: string };
  pagination: {
    label: string;
    previous: string;
    next: string;
    page: (page: number) => string;
    range: (from: number, to: number, total: number) => string;
    pageSize: string;
  };
  table: { loading: string; filters: string; clearFilters: string; noMatches: string };
  board: BoardMessages;
  combobox: { showSuggestions: string; loading: string };
  date: { pickDate: string };
  file: {
    /** On the field: click or drop, for one file or for more. */
    choose: string;
    chooseMultiple: string;
    maxSize: (size: string) => string;
    checking: string;
    uploading: string;
    ready: string;
    retry: string;
    remove: string;
  };
  toast: { region: string; dismiss: string };
  /** `MarkdownEditor`: the editor itself is named by the label of the field. */
  markdownEditor: {
    toolbar: string;
    bold: string;
    italic: string;
    strikethrough: string;
    code: string;
    heading: string;
    bulletList: string;
    orderedList: string;
    taskList: string;
    quote: string;
    codeBlock: string;
    table: string;
    link: string;
    /** Asked when a link is added; the answer is the web address. */
    linkAddress: string;
    loading: string;
  };
  templateField: {
    /** Button that opens the list of fields. */
    insertField: string;
    /** Name of the list of fields. */
    fields: string;
    /** Announced while the user types a field. */
    found: (count: number) => string;
  };
  breadcrumbs: { label: string };
  /** `Breadcrumb`; `breadcrumbs` is the trail above a page title (`PageHeader`). */
  breadcrumb: {
    label: string;
    more: string;
    /** Accessible name of the search field and the list of a level. */
    search: (kind: string) => string;
    loading: string;
    empty: string;
    hasMore: string;
  };
}

export const defaultUiMessages: UiMessages = {
  appFrame: { skipToContent: 'Skip to content' },
  button: { pending: 'Working…' },
  dialog: { close: 'Close' },
  pagination: {
    label: 'Pagination',
    previous: 'Previous page',
    next: 'Next page',
    page: (page) => `Page ${page}`,
    range: (from, to, total) => `${from}–${to} of ${total}`,
    pageSize: 'Rows per page',
  },
  table: {
    loading: 'Loading…',
    filters: 'Filters',
    clearFilters: 'Clear filters',
    noMatches: 'Nothing matches these filters.',
  },
  board: defaultBoardMessages,
  combobox: { showSuggestions: 'Show suggestions', loading: 'Loading…' },
  date: { pickDate: 'Pick a date' },
  file: {
    choose: 'Choose a file or drop it here',
    chooseMultiple: 'Choose files or drop them here',
    maxSize: (size) => `up to ${size}`,
    checking: 'Checking for viruses…',
    uploading: 'Uploading…',
    ready: 'Ready',
    retry: 'Try again',
    remove: 'Remove',
  },
  toast: { region: 'Notifications', dismiss: 'Dismiss' },
  markdownEditor: {
    toolbar: 'Formatting',
    bold: 'Bold',
    italic: 'Italic',
    strikethrough: 'Strikethrough',
    code: 'Code',
    heading: 'Heading',
    bulletList: 'Bulleted list',
    orderedList: 'Numbered list',
    taskList: 'Task list',
    quote: 'Quote',
    codeBlock: 'Code block',
    table: 'Table',
    link: 'Link',
    linkAddress: 'Web address of the link',
    loading: 'Loading the editor…',
  },
  templateField: {
    insertField: 'Insert a field',
    fields: 'Fields',
    found: (count) => (count === 1 ? '1 field' : `${count} fields`),
  },
  breadcrumbs: { label: 'Breadcrumbs' },
  breadcrumb: {
    label: 'Where you are',
    more: 'Show the levels in between',
    search: (kind) => `${kind}: search`,
    loading: 'Loading…',
    empty: 'Nothing found',
    hasMore: 'There are more: type to search',
  },
};

export type DeepPartial<T> = {
  [K in keyof T]?: T[K] extends (...args: never[]) => unknown ? T[K] : DeepPartial<T[K]>;
};

export function mergeMessages(overrides: DeepPartial<UiMessages> | undefined): UiMessages {
  if (!overrides) {
    return defaultUiMessages;
  }
  const merged: Record<string, unknown> = {};
  for (const [group, defaults] of Object.entries(defaultUiMessages)) {
    merged[group] = { ...defaults, ...(overrides as Record<string, object | undefined>)[group] };
  }
  return merged as unknown as UiMessages;
}
