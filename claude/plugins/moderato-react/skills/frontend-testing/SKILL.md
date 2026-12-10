---
name: frontend-testing
description: Applies Moderato frontend testing conventions - Storybook stories, Chromatic visual tests, Playwright end-to-end tests in three layers with data-testid selectors, Vitest for logic. Use when writing or reviewing frontend tests or stories.
paths:
  - "**/*.spec.ts"
  - "**/*.test.ts"
  - "**/*.test.tsx"
  - "**/*.stories.tsx"
  - "**/e2e/**"
---

# Moderato frontend testing

## UI components
- Stories for every state (loading, error, disabled, long text); Chromatic on every PR (changes need approval); axe checks.

## Playwright, three typed layers
1. Page object models: low-level UI access.
2. Functional actions: `fillCustomerForm(customer: CustomerInput)`.
3. Business flows: `openAccountForNewCustomer()`.

- Select with `getByTestId` (`data-testid`, forwarded via a `testId` prop): label changes don't break flows. Text and visuals are covered by other tests and Chromatic.
- Runs against a temporary environment (Compose generated from Aspire) or in a release gate. Smoke flows gate deployment to acceptance.

## Logic
Little logic in the frontend; where present (hooks, formatting): Vitest + Testing Library.
