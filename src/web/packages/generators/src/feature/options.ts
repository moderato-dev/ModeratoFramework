export interface FeatureOptions {
  /** Feature name in kebab-case (`customer-notes`); a `features-` prefix is dropped. */
  name: string;
  /** npm scope of the app's packages (`@acme`). */
  scope: string;
  /** The backend module the feature belongs to, PascalCase (`Catalog`): the host tags each operation with it, so the client filters on it. */
  module: string;
  /** The app's name in PascalCase (`Acme`): its API client generates from `../../<App>.Host/openapi/<App>.Host.json` (from `src/web-features/<kebab>/`). */
  app: string;
  /** Version range of the `@moderato-dev/*` packages: the framework version, or `workspace:*` inside the framework. */
  moderatoVersion: string;
  /** Permission that guards the feature's navigation entry; default `<name>.read`. */
  permission?: string;
  /**
   * Languages of the feature's locale files, base first: the app's `languages.json` (base + extra). Default `['en', 'nl']`.
   * A language without starter translations starts as a copy of the base language's, to be translated.
   */
  languages?: readonly string[];
}

export interface FeatureTemplate {
  /** Package directory name (`customer-notes`): the feature lives in `src/web-features/customer-notes/`. */
  directory: string;
  packageName: string;
  namespace: string;
  /** Relative path → content. The generated API client and `messages.gen.ts` are added by `renderFeature`. */
  files: Record<string, string>;
  /** Stand-in for the module's operations in the host document, only so the new feature compiles and tests at once; never written. */
  starterOpenApi: string;
  /** Tag of the module's operations in the host document. */
  tag: string;
  baseLocalePath: string;
}
