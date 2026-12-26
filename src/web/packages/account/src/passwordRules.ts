import type { TypedTranslate, ResourceNamespaceMap } from '@moderato-dev/i18n';
import type { SignInProblem } from './flow.js';

/** The rules of the server (`IdentityOptions.Password`), sent with the step. */
export interface PasswordRules {
  minLength: number;
  minUniqueCharacters: number;
  isDigitRequired: boolean;
  isLowercaseRequired: boolean;
  isUppercaseRequired: boolean;
  isSymbolRequired: boolean;
}

type Translate = TypedTranslate<ResourceNamespaceMap['account']>;

/** The rules as text, to read before typing. */
export function ruleTexts(t: Translate, rules: PasswordRules): string[] {
  return [
    t('rule.minLength', { count: rules.minLength }),
    ...(rules.minUniqueCharacters > 1
      ? [t('rule.minUnique', { count: rules.minUniqueCharacters })]
      : []),
    ...(rules.isDigitRequired ? [t('rule.digit')] : []),
    ...(rules.isLowercaseRequired ? [t('rule.lowercase')] : []),
    ...(rules.isUppercaseRequired ? [t('rule.uppercase')] : []),
    ...(rules.isSymbolRequired ? [t('rule.symbol')] : []),
  ];
}

/** Why the server refused the password; a rule of the app itself comes with its own text. */
export function refusalTexts(
  t: Translate,
  rules: PasswordRules | undefined,
  problem: SignInProblem,
): string[] {
  const texts: Partial<Record<string, string>> = {
    ...(rules && {
      PasswordTooShort: t('rule.minLength', { count: rules.minLength }),
      PasswordRequiresUniqueChars: t('rule.minUnique', { count: rules.minUniqueCharacters }),
    }),
    PasswordRequiresDigit: t('rule.digit'),
    PasswordRequiresLower: t('rule.lowercase'),
    PasswordRequiresUpper: t('rule.uppercase'),
    PasswordRequiresNonAlphanumeric: t('rule.symbol'),
    PasswordUnchanged: t('rule.unchanged'),
    PasswordBreached: t('rule.breached'),
  };
  const reasons = (problem.reasons ?? []).map(
    ({ code, description }) => texts[code] ?? description,
  );
  return [...new Set(reasons)];
}
