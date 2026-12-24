import type {
  AlertProps,
  ButtonProps,
  DialogProps,
  EmptyStateProps,
  ErrorSummaryProps,
  FormProps,
  SelectProps,
  TextFieldProps,
  TextProps,
} from '@moderato-dev/ui-contracts';
import type { ReactNode } from 'react';

// Bound by vitest.config.ts. The real adapter is tested in ui-tailwind.
export const Alert = ({ title, children, actions, tone, testId }: AlertProps) => (
  <div role={tone === 'danger' ? 'alert' : 'status'} data-tone={tone} data-testid={testId}>
    {title ? <strong>{title}</strong> : null}
    {children}
    {actions}
  </div>
);

export const Button = ({ children, type = 'button', isDisabled, onPress, testId }: ButtonProps) => (
  <button type={type} disabled={isDisabled} onClick={onPress} data-testid={testId}>
    {children}
  </button>
);

export const Dialog = ({ isOpen, title, children, actions, testId }: DialogProps) =>
  isOpen ? (
    <div role="alertdialog" aria-label={title} data-testid={testId}>
      {children}
      {actions}
    </div>
  ) : null;

export const EmptyState = ({ title, action, testId }: EmptyStateProps) => (
  <div data-testid={testId}>
    <h2>{title}</h2>
    {action}
  </div>
);

export const Text = ({ children, testId }: TextProps) => <p data-testid={testId}>{children}</p>;

export const ToastProvider = ({ children }: { children: ReactNode }) => children;

export const Select = ({ name, label, options, value, onChange, testId }: SelectProps) => (
  <>
    <label htmlFor={name}>{label}</label>
    <select
      id={name}
      data-testid={testId}
      value={value ?? ''}
      onChange={(e) => {
        onChange(e.target.value);
      }}
    >
      {options.map((o) => (
        <option key={o.value} value={o.value}>
          {o.label}
        </option>
      ))}
    </select>
  </>
);

export const Form = ({ children, summary, onSubmit, ...aria }: FormProps) => (
  <form
    noValidate
    aria-label={aria['aria-label']}
    onSubmit={(e) => {
      e.preventDefault();
      onSubmit();
    }}
  >
    {summary}
    {children}
  </form>
);

export const ErrorSummary = ({ errors, title, testId }: ErrorSummaryProps) =>
  errors.length === 0 ? null : (
    <div role="alert" data-testid={testId}>
      <h2>{title}</h2>
      {errors.map((e) => (
        <a key={e.name} href={`#${e.name}`}>
          {e.message}
        </a>
      ))}
    </div>
  );

export const TextField = ({
  name,
  label,
  value,
  onChange,
  onBlur,
  error,
  isRequired,
  maxLength,
}: TextFieldProps) => (
  <div>
    <label htmlFor={name}>{label}</label>
    <input
      id={name}
      value={value}
      required={isRequired}
      maxLength={maxLength}
      aria-invalid={error ? true : undefined}
      onChange={(e) => {
        onChange(e.target.value);
      }}
      onBlur={onBlur}
    />
    {error ? <p>{error}</p> : null}
  </div>
);
