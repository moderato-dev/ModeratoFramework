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
  breadcrumbs: { label: string };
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
  breadcrumbs: { label: 'Breadcrumbs' },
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
