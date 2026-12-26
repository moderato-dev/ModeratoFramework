interface ImportMetaEnv {
  /** The app version of this build (ADR-0046): the pipeline sets it from the git tag (MinVer); absent in a local build. */
  readonly VITE_APP_VERSION?: string;
}
