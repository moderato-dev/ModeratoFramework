import {
  useUiEnvironment,
  type AlertProps,
  type BreadcrumbProps,
  type ButtonProps,
  type CardProps,
  type CheckboxProps,
  type DialogProps,
  type EmptyStateProps,
  type ErrorSummaryProps,
  type FileFieldProps,
  type FormProps,
  type GridProps,
  type LinkProps,
  type NumberFieldProps,
  type PageHeaderProps,
  type SectionLayoutProps,
  type SelectProps,
  type StackProps,
  type TextFieldProps,
  type TextProps,
} from '@moderato-dev/ui-contracts';
import { useState, type ReactNode } from 'react';

// Bound by vitest.config.ts. The real adapter is tested in ui-tailwind.
export const Alert = ({
  title,
  children,
  actions,
  tone,
  scrollIntoViewFor,
  testId,
}: AlertProps) => (
  <div
    role={tone === 'danger' ? 'alert' : 'status'}
    data-tone={tone}
    data-comes-into-view={scrollIntoViewFor !== undefined}
    data-testid={testId}
  >
    {title ? <strong>{title}</strong> : null}
    {children}
    {actions}
  </div>
);

// Every level is a button that opens its list; a search field and the options of the open list follow.
export const Breadcrumb = ({
  levels,
  options = [],
  selectedId,
  onSearch,
  onSelect,
  error,
  testId,
}: BreadcrumbProps) => {
  const [open, setOpen] = useState('');
  return (
    <nav data-testid={testId}>
      {levels.map((level) =>
        level.href === undefined ? (
          <button
            key={level.id}
            data-testid={`${testId}-${level.id}`}
            onClick={() => {
              setOpen(level.id);
              onSearch?.(level.id, '');
            }}
          >
            {level.kind}: {level.label} {level.status}
          </button>
        ) : (
          <a key={level.id} data-testid={`${testId}-${level.id}`} href={level.href}>
            {level.kind}: {level.label}
          </a>
        ),
      )}
      {open ? (
        <input
          data-testid={`${testId}-${open}-search`}
          onChange={(event) => onSearch?.(open, event.target.value)}
        />
      ) : null}
      {options.map((option) => (
        <button
          key={option.id}
          data-testid={`${testId}-${open}-option-${option.id}`}
          aria-pressed={option.id === selectedId}
          onClick={() => onSelect?.(open, option.id)}
        >
          {option.label}
        </button>
      ))}
      {error ? <p role="alert">{error}</p> : null}
    </nav>
  );
};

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

export const Grid = ({ children, testId }: GridProps) => <div data-testid={testId}>{children}</div>;

export const Card = ({ title, children, testId }: CardProps) => (
  <section data-testid={testId}>
    <h2>{title}</h2>
    {children}
  </section>
);

export function Link({ to, children, isExternal, testId }: LinkProps) {
  const { hrefOf } = useUiEnvironment();
  return (
    <a href={isExternal ? to : hrefOf(to)} data-testid={testId}>
      {children}
    </a>
  );
}

export const Stack = ({ children, testId }: StackProps) => (
  <div data-testid={testId}>{children}</div>
);

export const PageHeader = ({ title }: PageHeaderProps) => <h1>{title}</h1>;

export const Badge = ({ children, testId }: { children: ReactNode; testId?: string }) => (
  <span data-testid={testId}>{children}</span>
);

export const Popover = ({
  trigger,
  children,
  testId,
}: {
  trigger: ReactNode;
  children: ReactNode;
  testId?: string;
}) => (
  <div data-testid={testId}>
    <div data-testid="bell-trigger">{trigger}</div>
    {children}
  </div>
);

export const Spinner = () => <p data-testid="loading" />;

export const SectionLayout = ({
  label,
  items,
  currentId,
  listTo,
  children,
  testId,
}: SectionLayoutProps) => (
  <div>
    <nav aria-label={label}>
      {items.map((item) => (
        <a
          key={item.id}
          href={item.to}
          data-testid={`${testId}-${item.id}`}
          aria-current={item.id === currentId ? 'page' : undefined}
        >
          {item.label} {item.description}
        </a>
      ))}
    </nav>
    {currentId === undefined ? null : (
      <a href={listTo} data-testid={`${testId}-back`}>
        {label}
      </a>
    )}
    {children}
  </div>
);

export const ToastProvider = ({ children }: { children: ReactNode }) => children;

export const NumberField = ({
  name,
  label,
  value,
  onChange,
  onBlur,
  error,
  description,
  isRequired,
  isReadOnly,
  testId,
}: NumberFieldProps) => (
  <TextField
    name={name}
    label={label}
    value={value === null ? '' : String(value)}
    onChange={(text) => {
      onChange(text === '' ? null : Number(text));
    }}
    {...(onBlur ? { onBlur } : {})}
    {...(description ? { description } : {})}
    {...(testId ? { testId } : {})}
    error={error}
    isRequired={isRequired ?? false}
    isReadOnly={isReadOnly ?? false}
  />
);

export const Checkbox = ({
  name,
  label,
  isSelected,
  onChange,
  onBlur,
  isDisabled,
  testId,
}: CheckboxProps) => (
  <label>
    <input
      type="checkbox"
      name={name}
      data-testid={testId}
      checked={isSelected}
      disabled={isDisabled}
      onChange={(e) => {
        onChange(e.target.checked);
      }}
      onBlur={onBlur}
    />
    {label}
  </label>
);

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
  isReadOnly,
  description,
  type,
  autoComplete,
  maxLength,
  testId,
}: TextFieldProps) => (
  <div>
    <label htmlFor={name}>{label}</label>
    <input
      id={name}
      type={type}
      autoComplete={autoComplete}
      readOnly={isReadOnly}
      aria-describedby={error ? `${name}-error` : description ? `${name}-description` : undefined}
      data-testid={testId}
      value={value}
      required={isRequired}
      maxLength={maxLength}
      aria-invalid={error ? true : undefined}
      onChange={(e) => {
        onChange(e.target.value);
      }}
      onBlur={onBlur}
    />
    {description ? <p id={`${name}-description`}>{description}</p> : null}
    {error ? <p id={`${name}-error`}>{error}</p> : null}
  </div>
);

export const FileField = (props: FileFieldProps) => (
  <div>
    <label htmlFor={props.name}>{props.label}</label>
    <input
      id={props.name}
      type="file"
      multiple={props.allowsMultiple}
      data-testid={props.testId}
      onChange={(e) => {
        props.onSelect(Array.from(e.target.files ?? []));
      }}
    />
    {props.files.map((file) => (
      <div key={file.id} data-testid={`${props.testId}-file`} data-state={file.state}>
        {file.name}
        {file.error ? <p>{file.error}</p> : null}
        {file.previewUrl ? (
          <img alt="" src={file.previewUrl} data-testid={`${props.testId}-preview`} />
        ) : null}
        {file.canRetry ? (
          <button
            type="button"
            data-testid={`${props.testId}-retry`}
            onClick={() => props.onRetry?.(file.id)}
          />
        ) : null}
        <button
          type="button"
          data-testid={`${props.testId}-remove`}
          onClick={() => {
            props.onRemove(file.id);
          }}
        />
      </div>
    ))}
  </div>
);
