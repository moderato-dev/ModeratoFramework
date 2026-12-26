import type { ErrorSummaryProps } from '@moderato-dev/ui-contracts';
import { use, useEffect, useRef } from 'react';
import styles from '../form.module.css';
import { FormIdContext } from '../../shared/shared.js';

const focusable =
  'input, select, textarea, button, [tabindex]:not([tabindex="-1"]), [role="spinbutton"]';

// Checkboxes have an id of their own: found by name, the first one that can be used.
function findField(id: string, name: string, form: ParentNode): HTMLElement | null {
  const named = [...form.querySelectorAll('input')].filter((input) => input.name === name);
  return document.getElementById(id) ?? named.find(({ disabled }) => !disabled) ?? named[0] ?? null;
}

// A date or radio group is not focusable itself: focus the first element inside it.
function focusField(element: HTMLElement | null): void {
  if (!element) {
    return;
  }
  const target = element.matches(focusable)
    ? element
    : (element.querySelector<HTMLElement>(focusable) ?? element);
  target.focus();
  target.scrollIntoView({ block: 'center' });
}

/** Errors after a failed submit: focused, announced, each linking to its field. */
export function ErrorSummary({ title, errors, focusOnChange = true, testId }: ErrorSummaryProps) {
  const prefix = use(FormIdContext);
  const ref = useRef<HTMLDivElement>(null);
  const signature = errors.map((e) => `${e.name}:${e.message}`).join('|');
  useEffect(() => {
    if (focusOnChange && signature) {
      // Leaving a number field commits its value with flushSync, which React refuses inside an effect.
      queueMicrotask(() => ref.current?.focus());
    }
  }, [focusOnChange, signature]);
  if (errors.length === 0) {
    return null;
  }
  const titleId = `${prefix ?? 'summary'}-error-summary`;
  return (
    <div
      ref={ref}
      className={styles.summary}
      role="alert"
      aria-labelledby={titleId}
      tabIndex={-1}
      data-testid={testId}
    >
      <h2 id={titleId} className={styles['summary__title']}>
        {title}
      </h2>
      <ul className={styles['summary__list']}>
        {errors.map((error) => {
          const id = prefix ? `${prefix}-${error.name}` : error.name;
          return (
            <li key={error.name}>
              <a
                href={`#${id}`}
                className={styles['summary__link']}
                onClick={(event) => {
                  event.preventDefault();
                  focusField(
                    findField(id, error.name, event.currentTarget.closest('form') ?? document),
                  );
                }}
              >
                {error.message}
              </a>
            </li>
          );
        })}
      </ul>
    </div>
  );
}
