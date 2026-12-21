import type {
  ButtonProps,
  ErrorSummaryProps,
  FormProps,
  TextFieldProps,
} from '@moderato-dev/ui-contracts';

/** Minimal native implementations of the contracts the shell tests render; the real adapter is tested in ui-tailwind. */
export const testComponents = {
  Button: ({ children, type = 'button', isDisabled, onPress }: ButtonProps) => (
    <button type={type} disabled={isDisabled} onClick={onPress}>
      {children}
    </button>
  ),
  Form: ({ children, summary, onSubmit, ...aria }: FormProps) => (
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
  ),
  ErrorSummary: ({ errors, title }: ErrorSummaryProps) =>
    errors.length === 0 ? null : (
      <div role="alert">
        <h2>{title}</h2>
        {errors.map((e) => (
          <a key={e.name} href={`#${e.name}`}>
            {e.message}
          </a>
        ))}
      </div>
    ),
  TextField: ({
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
  ),
};
