import styles from './shared.module.css';

/** Label text with a visual required marker; `required` on the control tells assistive technology. */
export function LabelText({
  label,
  isRequired,
}: {
  label: string;
  isRequired?: boolean | undefined;
}) {
  return (
    <>
      {label}
      {isRequired ? (
        <span className={styles['field__required']} aria-hidden="true">
          {' *'}
        </span>
      ) : null}
    </>
  );
}
