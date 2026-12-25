import type { TemplateFieldOption } from '@moderato-dev/ui-markdown-contracts';
import { useEffect, useRef } from 'react';
import styles from './TemplateField.module.css';

export interface FieldOptionsProps {
  id: string;
  label: string;
  options: readonly TemplateFieldOption[];
  active: number;
  onChoose: (field: TemplateFieldOption) => void;
}

export const optionId = (listId: string, index: number) => `${listId}-${index}`;

/** The focus stays in the text: the keys are handled there. */
export function FieldOptions({ id, label, options, active, onChoose }: FieldOptionsProps) {
  const activeOption = useRef<HTMLDivElement>(null);
  useEffect(() => {
    // jsdom, the DOM of the apps' tests, has no scrollIntoView.
    if (activeOption.current && 'scrollIntoView' in activeOption.current) {
      activeOption.current.scrollIntoView({ block: 'nearest' });
    }
  }, [active]);
  return (
    <div id={id} role="listbox" aria-label={label} className={styles.options}>
      {options.map((option, index) => (
        <div
          key={option.name}
          ref={index === active ? activeOption : undefined}
          id={optionId(id, index)}
          role="option"
          aria-selected={index === active}
          className={styles.option}
          tabIndex={-1}
          onMouseDown={(event) => {
            event.preventDefault();
            onChoose(option);
          }}
        >
          <span>{option.name}</span>
          {option.description ? (
            <span className={styles.optionHelp}>{option.description}</span>
          ) : null}
        </div>
      ))}
    </div>
  );
}
