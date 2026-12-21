import { createElement, type ComponentProps, type ReactElement, type ReactNode } from 'react';
import type { TableProps } from './data/Table/Table.contract.js';
import type { ContractName, UiComponents } from './names.js';
import { useContract, useContractComponent } from './provider.js';

/*
 * What features import: each component renders the adapter's implementation of its contract.
 * The implementation comes from context and is stable for the app's lifetime.
 */
type NonGeneric = Exclude<ContractName, 'Table'>;
type AnyProps = Record<string, unknown>;

function contract<K extends NonGeneric>(
  name: K,
): (props: ComponentProps<UiComponents[K]>) => ReactNode {
  const Contract = (props: ComponentProps<UiComponents[K]>) =>
    createElement(useContractComponent(name), props as AnyProps);
  Contract.displayName = name;
  return Contract;
}

export const Button = contract('Button');
export const Link = contract('Link');
export const TextField = contract('TextField');
export const NumberField = contract('NumberField');
export const Select = contract('Select');
export const Checkbox = contract('Checkbox');
export const Switch = contract('Switch');
export const RadioGroup = contract('RadioGroup');
export const DateField = contract('DateField');
export const Combobox = contract('Combobox');
export const Form = contract('Form');
export const Field = contract('Field');
export const ErrorSummary = contract('ErrorSummary');
export const Dialog = contract('Dialog');
export const Popover = contract('Popover');
export const Menu = contract('Menu');
export const Tabs = contract('Tabs');
export const Pagination = contract('Pagination');
export const DescriptionList = contract('DescriptionList');
export const Spinner = contract('Spinner');
export const Progress = contract('Progress');
export const Alert = contract('Alert');
export const Badge = contract('Badge');
export const ToastProvider = contract('ToastProvider');
export const Stack = contract('Stack');
export const Grid = contract('Grid');
export const Card = contract('Card');
export const Heading = contract('Heading');
export const Text = contract('Text');
export const EmptyState = contract('EmptyState');
export const PageHeader = contract('PageHeader');

export function Table<T>(props: TableProps<T>): ReactElement {
  const Impl: (p: TableProps<T>) => ReactElement | null = useContract('Table');
  return createElement(Impl, props);
}
