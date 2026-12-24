import {
  useUiEnvironment,
  type BreadcrumbLevel,
  type BreadcrumbProps,
} from '@moderato-dev/ui-contracts';
import { Autocomplete, Input, Menu, MenuItem, SearchField } from 'react-aria-components';
import { cx, fieldStyles } from '../../shared/shared.js';
import styles from './Breadcrumb.module.css';

export interface LevelListProps extends Omit<BreadcrumbProps, 'levels' | 'testId' | 'onSearch'> {
  level: BreadcrumbLevel;
  testId: string | undefined;
  onSearch: BreadcrumbProps['onSearch'] | undefined;
}

/** React Aria Autocomplete with a Menu: the focus stays in the search field, choosing an item is a jump. */
export function LevelList({
  level,
  testId,
  options = [],
  selectedId,
  onSearch,
  onSelect,
  isLoading,
  hasMore,
  error,
}: LevelListProps) {
  const texts = useUiEnvironment().messages.breadcrumb;
  const name = texts.search(level.kind);
  const emptyText = error ?? (isLoading ? texts.loading : texts.empty);
  return (
    <Autocomplete
      onInputChange={(search) => {
        onSearch?.(level.id, search);
      }}
    >
      {/* eslint-disable-next-line jsx-a11y/no-autofocus -- the list opens to search in it */}
      <SearchField aria-label={name} autoFocus>
        <Input
          className={cx(fieldStyles['field__control'])}
          data-testid={testId && `${testId}-search`}
        />
      </SearchField>
      <Menu
        aria-label={name}
        className={styles['list__options']}
        items={options}
        selectionMode="single"
        disallowEmptySelection
        selectedKeys={selectedId === undefined ? [] : [selectedId]}
        onAction={(id) => {
          onSelect?.(level.id, String(id));
        }}
      >
        {(option) => (
          <MenuItem
            id={option.id}
            textValue={option.label}
            className={styles['list__option']}
            data-testid={testId && `${testId}-option-${option.id}`}
          >
            {option.label}
            {option.id === selectedId ? <span aria-hidden="true">✓</span> : null}
          </MenuItem>
        )}
      </Menu>
      <div role="status" className={styles['list__status']}>
        {options.length === 0 ? emptyText : hasMore ? texts.hasMore : ''}
      </div>
    </Autocomplete>
  );
}
