import { useUiEnvironment, type ComboboxProps } from '@moderato-dev/ui-contracts';
import {
  Button as AriaButton,
  ComboBox,
  FieldError,
  Group,
  Input,
  Label,
  ListBox,
  ListBoxItem,
  Popover as AriaPopover,
  Text as AriaText,
} from 'react-aria-components';
import styles from '../fields.module.css';
import { LabelText } from '../../shared/LabelText.js';
import { fieldStyles as f, useFieldIds } from '../../shared/shared.js';

/** React Aria ComboBox: filtering, keyboard, `aria-activedescendant`; search server-side via `onInputChange`. */
export function Combobox({
  name,
  label,
  description,
  error,
  isRequired,
  isDisabled,
  isReadOnly,
  items,
  selectedId,
  onSelectionChange,
  inputValue,
  onInputChange,
  isLoading,
  emptyText,
  onBlur,
  testId,
}: ComboboxProps) {
  const { messages } = useUiEnvironment();
  const ids = useFieldIds(name, description, error);
  return (
    <ComboBox
      className={f.field}
      name={name}
      items={items}
      value={selectedId}
      onChange={(key) => {
        onSelectionChange(key === null ? null : String(key));
      }}
      {...(inputValue === undefined ? {} : { inputValue })}
      {...(onInputChange ? { onInputChange } : {})}
      {...(onBlur ? { onBlur } : {})}
      isRequired={isRequired ?? false}
      isDisabled={isDisabled ?? false}
      isReadOnly={isReadOnly ?? false}
      isInvalid={Boolean(error)}
      validationBehavior="aria"
      menuTrigger="focus"
      allowsEmptyCollection
    >
      <Label className={f['field__label']}>
        <LabelText label={label} isRequired={isRequired} />
      </Label>
      <Group className={styles.group} data-invalid={error ? true : undefined}>
        <Input id={ids.id} className={styles['group__input']} data-testid={testId} />
        <AriaButton
          className={styles['group__button']}
          aria-label={messages.combobox.showSuggestions}
        >
          <span aria-hidden="true">▾</span>
        </AriaButton>
      </Group>
      {description ? (
        <AriaText slot="description" className={f['field__description']}>
          {description}
        </AriaText>
      ) : null}
      <FieldError className={f['field__error']}>{error}</FieldError>
      <AriaPopover className={styles.popover}>
        <ListBox
          className={styles.listbox}
          renderEmptyState={() => (
            <div className={styles.empty}>{isLoading ? messages.combobox.loading : emptyText}</div>
          )}
        >
          {(item: ComboboxProps['items'][number]) => (
            <ListBoxItem id={item.id} textValue={item.label} className={styles.option}>
              <span>{item.label}</span>
              {item.description ? (
                <span className={styles['option__description']}>{item.description}</span>
              ) : null}
            </ListBoxItem>
          )}
        </ListBox>
      </AriaPopover>
    </ComboBox>
  );
}
