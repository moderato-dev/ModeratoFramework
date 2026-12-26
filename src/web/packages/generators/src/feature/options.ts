export interface FeatureOptions {
  /** Feature name in kebab-case (`customer-notes`); a `features-` prefix is dropped. */
  name: string;
  /** npm scope of the app's packages (`@acme`). */
  scope: string;
  /** The backend module the feature belongs to, PascalCase (`Catalog`): the host tags each operation with it; its client is `<scope>/api/<module-kebab>` (src/web/api). */
  module: string;
  /** The app's name in PascalCase (`Acme`). */
  app: string;
  /** Version range of the `@moderato-dev/*` packages: the framework version, or `workspace:*` inside the framework. */
  moderatoVersion: string;
  /** Permission that guards the feature's navigation entry; default `<module>.<name>.list`, as the backend template names it. */
  permission?: string;
  /**
   * Languages of the feature's locale files, base first: the app's `languages.json` (base + extra). Default `['en', 'nl']`.
   * A language without starter translations starts as a copy of the base language's, to be translated.
   */
  languages?: readonly string[];
}

export interface FeatureTemplate {
  /** Package directory name (`customer-notes`): the feature lives in `src/web/features/customer-notes/`. */
  directory: string;
  packageName: string;
  namespace: string;
  /** Relative path → content. `messages.gen.ts` is added by `renderFeature`. */
  files: Record<string, string>;
  /** The module's entry of the app's API client: `<scope>/api/<module-kebab>`. */
  apiModule: string;
  baseLocalePath: string;
}
