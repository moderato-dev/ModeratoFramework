# UI and styling

- Contracts in `ui-contracts`; adapters implement them (Tailwind or client library); features import contracts only.
- Tailwind or custom CSS, always BEM + CSS modules (scoped).
- Tokens as CSS custom properties: spacing, colour, typography, radius. Components use tokens only → consistent layout by default.
- WCAG 2.2 AA built into components; axe checks in Storybook and Playwright.
- Every UI component: Storybook stories + Chromatic (see `frontend-testing`).
