import type { ComponentType, ReactElement, ReactNode, Ref } from 'react';

/**
 * Component contracts. Every text is already translated by the caller; every component forwards
 * `testId` to `data-testid` on its main element. No styling props: the adapter decides how it looks.
 */
export interface BaseProps {
  /** Forwarded to `data-testid` for Playwright (`getByTestId`). */
  testId?: string;
}

export type Tone = 'neutral' | 'info' | 'success' | 'warning' | 'danger';
export type Space = 'none' | 'xs' | 'sm' | 'md' | 'lg' | 'xl';

// ---------- Actions ----------
export interface ButtonProps extends BaseProps {
  children: ReactNode;
  variant?: 'primary' | 'secondary' | 'danger' | 'ghost';
  size?: 'sm' | 'md';
  /** Default `button`; `submit` inside a `Form`. */
  type?: 'button' | 'submit' | 'reset';
  isDisabled?: boolean;
  /** Shows progress, keeps focus, ignores presses; announced via `aria-busy`. */
  isPending?: boolean;
  onPress?: () => void;
  /** Required when `children` is not text (icon-only button). */
  'aria-label'?: string;
  ref?: Ref<HTMLButtonElement>;
}

export interface LinkProps extends BaseProps {
  /** App path (`/accounts/42`) or absolute URL when `isExternal`. */
  to: string;
  children: ReactNode;
  isExternal?: boolean;
  variant?: 'inline' | 'standalone';
}

// ---------- Form fields ----------
/** Shared by every field: label, help, error and native validation attributes. */
export interface FieldBaseProps extends BaseProps {
  /** Form field name; also used for `id`, error mapping and the error summary link. */
  name: string;
  label: string;
  description?: string;
  /** Translated error; sets `aria-invalid` and links the message via `aria-describedby`. */
  error?: string | undefined;
  isRequired?: boolean;
  isDisabled?: boolean;
  isReadOnly?: boolean;
  onBlur?: () => void;
}

export interface TextFieldProps extends FieldBaseProps {
  value: string;
  onChange: (value: string) => void;
  type?: 'text' | 'email' | 'tel' | 'url' | 'password' | 'search';
  minLength?: number;
  maxLength?: number;
  pattern?: string;
  autoComplete?: string;
  placeholder?: string;
  /** Renders a `<textarea>` with this many rows. */
  rows?: number;
  inputMode?: 'text' | 'numeric' | 'decimal' | 'email' | 'tel' | 'url' | 'search' | 'none';
}

export interface NumberFieldProps extends FieldBaseProps {
  value: number | null;
  onChange: (value: number | null) => void;
  minValue?: number;
  maxValue?: number;
  step?: number;
  /** Locale-aware display, e.g. `{ style: 'currency', currency: 'EUR' }`. */
  formatOptions?: Intl.NumberFormatOptions;
}

export interface Option {
  value: string;
  label: string;
  isDisabled?: boolean;
}

export interface SelectProps extends FieldBaseProps {
  options: readonly Option[];
  value: string | null;
  onChange: (value: string | null) => void;
  /** Shown as the empty first option; omit to force a choice. */
  placeholder?: string;
}

export interface CheckboxProps extends Omit<FieldBaseProps, 'isReadOnly'> {
  isSelected: boolean;
  onChange: (isSelected: boolean) => void;
  isIndeterminate?: boolean;
}

export type SwitchProps = Omit<CheckboxProps, 'isIndeterminate'>;

export interface RadioGroupProps extends FieldBaseProps {
  options: readonly Option[];
  value: string | null;
  onChange: (value: string) => void;
  orientation?: 'horizontal' | 'vertical';
}

export interface DateFieldProps extends FieldBaseProps {
  /** ISO calendar date `YYYY-MM-DD` (the API format), or `null`. */
  value: string | null;
  onChange: (value: string | null) => void;
  minValue?: string;
  maxValue?: string;
}

export interface ComboboxItem {
  id: string;
  label: string;
  description?: string;
}

export interface ComboboxProps extends FieldBaseProps {
  items: readonly ComboboxItem[];
  selectedId: string | null;
  onSelectionChange: (id: string | null) => void;
  /** Controlled search text: filter server-side (async) in `onInputChange`. */
  inputValue?: string;
  onInputChange?: (value: string) => void;
  isLoading?: boolean;
  /** Shown when `items` is empty. */
  emptyText?: string;
}

// ---------- Form ----------
export interface FormProps extends BaseProps {
  /** Called on submit; the adapter prevents the native submit and disables browser validation bubbles. */
  onSubmit: () => void;
  children: ReactNode;
  'aria-label'?: string;
  /** Rendered above the fields, e.g. an `ErrorSummary`. */
  summary?: ReactNode;
}

/** Wiring for a custom control inside `Field`. */
export interface FieldControlProps {
  id: string;
  name: string;
  'aria-describedby'?: string;
  'aria-invalid'?: true;
  'aria-required'?: true;
}

export interface FieldProps extends Omit<FieldBaseProps, 'onBlur'> {
  children: (control: FieldControlProps) => ReactNode;
}

export interface ErrorSummaryItem {
  /** Field name; the summary links to the field (`#<name>`). */
  name: string;
  message: string;
}

export interface ErrorSummaryProps extends BaseProps {
  title: string;
  errors: readonly ErrorSummaryItem[];
  /** Move focus to the summary when it appears (after a failed submit). Default true. */
  focusOnChange?: boolean;
}

// ---------- Overlays ----------
export interface DialogProps extends BaseProps {
  isOpen: boolean;
  onOpenChange: (isOpen: boolean) => void;
  title: string;
  children: ReactNode;
  /** Action buttons, rendered last. */
  actions?: ReactNode;
  /** `alertdialog` for confirmations that interrupt. */
  role?: 'dialog' | 'alertdialog';
  /** Escape and backdrop close the dialog. Default true. */
  isDismissable?: boolean;
}

export interface PopoverProps extends BaseProps {
  /** Text or content of the trigger button. */
  trigger: ReactNode;
  /** Accessible name of the trigger when `trigger` is not text. */
  triggerLabel?: string;
  children: ReactNode;
}

export interface MenuItem {
  id: string;
  label: string;
  isDisabled?: boolean;
  tone?: 'neutral' | 'danger';
}

export interface MenuProps extends BaseProps {
  /** Trigger text. */
  label: string;
  items: readonly MenuItem[];
  onAction: (id: string) => void;
}

// ---------- Navigation ----------
export interface TabItem {
  id: string;
  label: string;
  content: ReactNode;
  isDisabled?: boolean;
}

export interface TabsProps extends BaseProps {
  'aria-label': string;
  tabs: readonly TabItem[];
  /** Controlled selection (keep it in the URL). */
  selectedId?: string;
  onSelectionChange?: (id: string) => void;
}

export interface PaginationProps extends BaseProps {
  /** 1-based, as in `PagedResult`. */
  page: number;
  pageSize: number;
  totalItems: number;
  totalPages: number;
  onPageChange: (page: number) => void;
  onPageSizeChange?: (pageSize: number) => void;
  pageSizeOptions?: readonly number[];
}

// ---------- Data ----------
export type SortDirection = 'ascending' | 'descending';

export interface TableSort {
  column: string;
  direction: SortDirection;
}

export interface TableColumn<T> {
  id: string;
  header: string;
  cell: (row: T) => ReactNode;
  isSortable?: boolean;
  /** The column that names the row (screen readers announce it). One per table. */
  isRowHeader?: boolean;
  align?: 'start' | 'end';
}

export interface TableProps<T> extends BaseProps {
  /** Accessible name of the table. */
  caption: string;
  columns: readonly TableColumn<T>[];
  rows: readonly T[];
  getRowId: (row: T) => string;
  /** Server-side sort: controlled, put it in the URL. */
  sort?: TableSort;
  onSortChange?: (sort: TableSort) => void;
  selectionMode?: 'none' | 'single' | 'multiple';
  selectedIds?: ReadonlySet<string>;
  onSelectionChange?: (ids: ReadonlySet<string>) => void;
  onRowAction?: (id: string) => void;
  isLoading?: boolean;
  /** Shown when `rows` is empty and not loading. */
  emptyState?: ReactNode;
}

export interface DescriptionListProps extends BaseProps {
  items: readonly { term: string; description: ReactNode }[];
}

// ---------- Feedback ----------
export interface SpinnerProps extends BaseProps {
  /** Announced text (`role=status`). */
  label: string;
  size?: 'sm' | 'md' | 'lg';
}

export interface ProgressProps extends BaseProps {
  label: string;
  /** Omit for indeterminate progress. */
  value?: number;
  max?: number;
}

export interface AlertProps extends BaseProps {
  tone: Exclude<Tone, 'neutral'>;
  title?: string;
  children: ReactNode;
  actions?: ReactNode;
  /** `assertive` interrupts (errors after an action); default `polite` for info/success. */
  live?: 'polite' | 'assertive' | 'off';
}

export interface BadgeProps extends BaseProps {
  tone?: Tone;
  children: ReactNode;
}

export interface ToastOptions {
  tone: Exclude<Tone, 'neutral'>;
  title: string;
  description?: string;
  /** Milliseconds; omit for the adapter default; `0` keeps it until dismissed. */
  timeout?: number;
}

export interface ToastApi {
  show: (toast: ToastOptions) => string;
  dismiss: (id: string) => void;
}

// ---------- Layout and text ----------
export interface StackProps extends BaseProps {
  children: ReactNode;
  direction?: 'row' | 'column';
  gap?: Space;
  align?: 'start' | 'center' | 'end' | 'stretch' | 'baseline';
  justify?: 'start' | 'center' | 'end' | 'between';
  wrap?: boolean;
}

export interface GridProps extends BaseProps {
  children: ReactNode;
  /** Minimum column width token; columns repeat to fill the row. */
  minColumnWidth?: 'sm' | 'md' | 'lg';
  gap?: Space;
}

export interface CardProps extends BaseProps {
  title?: string;
  headingLevel?: 2 | 3 | 4;
  children: ReactNode;
  actions?: ReactNode;
}

export interface HeadingProps extends BaseProps {
  level: 1 | 2 | 3 | 4 | 5 | 6;
  children: ReactNode;
}

export interface TextProps extends BaseProps {
  children: ReactNode;
  tone?: 'default' | 'muted' | Exclude<Tone, 'neutral' | 'info'>;
  size?: 'sm' | 'md' | 'lg';
  weight?: 'regular' | 'bold';
}

export interface EmptyStateProps extends BaseProps {
  title: string;
  description?: string;
  action?: ReactNode;
}

export interface PageHeaderProps extends BaseProps {
  /** The page's `h1`. */
  title: string;
  description?: string;
  actions?: ReactNode;
  breadcrumbs?: readonly { label: string; to?: string }[];
}

/** Every contract an adapter implements. */
export interface UiComponents {
  Button: ComponentType<ButtonProps>;
  Link: ComponentType<LinkProps>;
  TextField: ComponentType<TextFieldProps>;
  NumberField: ComponentType<NumberFieldProps>;
  Select: ComponentType<SelectProps>;
  Checkbox: ComponentType<CheckboxProps>;
  Switch: ComponentType<SwitchProps>;
  RadioGroup: ComponentType<RadioGroupProps>;
  DateField: ComponentType<DateFieldProps>;
  Combobox: ComponentType<ComboboxProps>;
  Form: ComponentType<FormProps>;
  Field: ComponentType<FieldProps>;
  ErrorSummary: ComponentType<ErrorSummaryProps>;
  Dialog: ComponentType<DialogProps>;
  Popover: ComponentType<PopoverProps>;
  Menu: ComponentType<MenuProps>;
  Tabs: ComponentType<TabsProps>;
  Pagination: ComponentType<PaginationProps>;
  Table: <T>(props: TableProps<T>) => ReactElement | null;
  DescriptionList: ComponentType<DescriptionListProps>;
  Spinner: ComponentType<SpinnerProps>;
  Progress: ComponentType<ProgressProps>;
  Alert: ComponentType<AlertProps>;
  Badge: ComponentType<BadgeProps>;
  /** Hosts the toast region and provides `useToast` (via `ToastContext`). */
  ToastProvider: ComponentType<{ children: ReactNode }>;
  Stack: ComponentType<StackProps>;
  Grid: ComponentType<GridProps>;
  Card: ComponentType<CardProps>;
  Heading: ComponentType<HeadingProps>;
  Text: ComponentType<TextProps>;
  EmptyState: ComponentType<EmptyStateProps>;
  PageHeader: ComponentType<PageHeaderProps>;
}

export type ContractName = keyof UiComponents;

/** Runtime list of the contracts, for adapter conformance tests. */
export const contractNames = [
  'Button',
  'Link',
  'TextField',
  'NumberField',
  'Select',
  'Checkbox',
  'Switch',
  'RadioGroup',
  'DateField',
  'Combobox',
  'Form',
  'Field',
  'ErrorSummary',
  'Dialog',
  'Popover',
  'Menu',
  'Tabs',
  'Pagination',
  'Table',
  'DescriptionList',
  'Spinner',
  'Progress',
  'Alert',
  'Badge',
  'ToastProvider',
  'Stack',
  'Grid',
  'Card',
  'Heading',
  'Text',
  'EmptyState',
  'PageHeader',
] as const satisfies readonly ContractName[];

/** Compile-time check: `contractNames` lists every key of `UiComponents`. */
type Missing = Exclude<ContractName, (typeof contractNames)[number]>;
export const contractNamesAreComplete: [Missing] extends [never] ? true : Missing = true;
