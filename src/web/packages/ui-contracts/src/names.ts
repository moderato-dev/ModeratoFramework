import type { ComponentType, ReactElement } from 'react';
import type { ButtonProps } from './actions/Button/Button.contract.js';
import type { LinkProps } from './actions/Link/Link.contract.js';
import type { ToggleButtonProps } from './actions/ToggleButton/ToggleButton.contract.js';
import type { ToggleButtonGroupProps } from './actions/ToggleButtonGroup/ToggleButtonGroup.contract.js';
import type { BoardProps } from './data/Board/Board.contract.js';
import type { DescriptionListProps } from './data/DescriptionList/DescriptionList.contract.js';
import type { FileListProps } from './data/FileList/FileList.contract.js';
import type { QrCodeProps } from './data/QrCode/QrCode.contract.js';
import type { TableProps } from './data/Table/Table.contract.js';
import type { TreeProps } from './data/Tree/Tree.contract.js';
import type { AlertProps } from './feedback/Alert/Alert.contract.js';
import type { BadgeProps } from './feedback/Badge/Badge.contract.js';
import type { ProgressProps } from './feedback/Progress/Progress.contract.js';
import type { SpinnerProps } from './feedback/Spinner/Spinner.contract.js';
import type { StatusBadgeProps } from './feedback/StatusBadge/StatusBadge.contract.js';
import type { ToastProviderProps } from './feedback/ToastProvider/ToastProvider.contract.js';
import type { CheckboxProps } from './fields/Checkbox/Checkbox.contract.js';
import type { ComboboxProps } from './fields/Combobox/Combobox.contract.js';
import type { DateFieldProps } from './fields/DateField/DateField.contract.js';
import type { DateTimeFieldProps } from './fields/DateTimeField/DateTimeField.contract.js';
import type { FileFieldProps } from './fields/FileField/FileField.contract.js';
import type { NumberFieldProps } from './fields/NumberField/NumberField.contract.js';
import type { RadioGroupProps } from './fields/RadioGroup/RadioGroup.contract.js';
import type { SelectProps } from './fields/Select/Select.contract.js';
import type { SwitchProps } from './fields/Switch/Switch.contract.js';
import type { TextFieldProps } from './fields/TextField/TextField.contract.js';
import type { ErrorSummaryProps } from './form/ErrorSummary/ErrorSummary.contract.js';
import type { FieldProps } from './form/Field/Field.contract.js';
import type { FormProps } from './form/Form/Form.contract.js';
import type { AppFrameProps } from './layout/AppFrame/AppFrame.contract.js';
import type { CardProps } from './layout/Card/Card.contract.js';
import type { EmptyStateProps } from './layout/EmptyState/EmptyState.contract.js';
import type { GridProps } from './layout/Grid/Grid.contract.js';
import type { HeadingProps } from './layout/Heading/Heading.contract.js';
import type { PageHeaderProps } from './layout/PageHeader/PageHeader.contract.js';
import type { SectionLayoutProps } from './layout/SectionLayout/SectionLayout.contract.js';
import type { StackProps } from './layout/Stack/Stack.contract.js';
import type { TextProps } from './layout/Text/Text.contract.js';
import type { BreadcrumbProps } from './navigation/Breadcrumb/Breadcrumb.contract.js';
import type { PaginationProps } from './navigation/Pagination/Pagination.contract.js';
import type { TabsProps } from './navigation/Tabs/Tabs.contract.js';
import type { DialogProps } from './overlays/Dialog/Dialog.contract.js';
import type { MenuProps } from './overlays/Menu/Menu.contract.js';
import type { PopoverProps } from './overlays/Popover/Popover.contract.js';
import type { SidePanelProps } from './overlays/SidePanel/SidePanel.contract.js';

/** Every contract an adapter implements. */
export interface UiComponents {
  Button: ComponentType<ButtonProps>;
  Link: ComponentType<LinkProps>;
  ToggleButton: ComponentType<ToggleButtonProps>;
  ToggleButtonGroup: ComponentType<ToggleButtonGroupProps>;
  TextField: ComponentType<TextFieldProps>;
  NumberField: ComponentType<NumberFieldProps>;
  Select: ComponentType<SelectProps>;
  Checkbox: ComponentType<CheckboxProps>;
  Switch: ComponentType<SwitchProps>;
  RadioGroup: ComponentType<RadioGroupProps>;
  DateField: ComponentType<DateFieldProps>;
  DateTimeField: ComponentType<DateTimeFieldProps>;
  Combobox: ComponentType<ComboboxProps>;
  FileField: ComponentType<FileFieldProps>;
  Form: ComponentType<FormProps>;
  Field: ComponentType<FieldProps>;
  ErrorSummary: ComponentType<ErrorSummaryProps>;
  Dialog: ComponentType<DialogProps>;
  SidePanel: ComponentType<SidePanelProps>;
  Popover: ComponentType<PopoverProps>;
  Menu: ComponentType<MenuProps>;
  Tabs: ComponentType<TabsProps>;
  Breadcrumb: ComponentType<BreadcrumbProps>;
  Pagination: ComponentType<PaginationProps>;
  Table: <T>(props: TableProps<T>) => ReactElement | null;
  Tree: ComponentType<TreeProps>;
  Board: ComponentType<BoardProps>;
  DescriptionList: ComponentType<DescriptionListProps>;
  FileList: ComponentType<FileListProps>;
  QrCode: ComponentType<QrCodeProps>;
  Spinner: ComponentType<SpinnerProps>;
  Progress: ComponentType<ProgressProps>;
  Alert: ComponentType<AlertProps>;
  Badge: ComponentType<BadgeProps>;
  StatusBadge: ComponentType<StatusBadgeProps>;
  /** Hosts the toast region and provides `useToast` (via `ToastContext`). */
  ToastProvider: ComponentType<ToastProviderProps>;
  AppFrame: ComponentType<AppFrameProps>;
  Stack: ComponentType<StackProps>;
  Grid: ComponentType<GridProps>;
  Card: ComponentType<CardProps>;
  Heading: ComponentType<HeadingProps>;
  Text: ComponentType<TextProps>;
  EmptyState: ComponentType<EmptyStateProps>;
  PageHeader: ComponentType<PageHeaderProps>;
  SectionLayout: ComponentType<SectionLayoutProps>;
}

export type ContractName = keyof UiComponents;

/** Runtime list of the contracts, for adapter conformance tests. */
export const contractNames = [
  'Button',
  'Link',
  'ToggleButton',
  'ToggleButtonGroup',
  'TextField',
  'NumberField',
  'Select',
  'Checkbox',
  'Switch',
  'RadioGroup',
  'DateField',
  'DateTimeField',
  'Combobox',
  'FileField',
  'Form',
  'Field',
  'ErrorSummary',
  'Dialog',
  'Popover',
  'Menu',
  'Tabs',
  'Breadcrumb',
  'Pagination',
  'Table',
  'DescriptionList',
  'FileList',
  'QrCode',
  'Spinner',
  'Progress',
  'Alert',
  'Badge',
  'StatusBadge',
  'ToastProvider',
  'AppFrame',
  'Stack',
  'Grid',
  'Card',
  'Heading',
  'Text',
  'EmptyState',
  'PageHeader',
  'SectionLayout',
  'Tree',
  'Board',
  'SidePanel',
] as const satisfies readonly ContractName[];

// Compile-time check: `contractNames` lists every key of `UiComponents`.
type Missing = Exclude<ContractName, (typeof contractNames)[number]>;
export const contractNamesAreComplete: [Missing] extends [never] ? true : Missing = true;
