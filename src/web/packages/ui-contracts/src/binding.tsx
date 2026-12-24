import { lazy, Suspense, type ComponentType } from 'react';

/** For a contract package: what its `./components` exports until `moderatoUi()` binds them; rendering one throws. */
export function unboundComponent(name: string): (props: unknown) => never {
  return () => {
    throw new Error(
      `'${name}' is not bound: add moderatoUi() of '@moderato-dev/ui-contracts/vite' to the Vite or Vitest config, and the contract package to the dependencies of the package that uses it.`,
    );
  };
}

/** For `moderatoUi()`: stands in for a component without an implementation, in development only. */
export function missingComponent(message: string): ComponentType {
  const Missing = () => (
    <div role="alert" style={{ border: '2px solid', padding: '0.5rem' }}>
      {message}
    </div>
  );
  return Missing;
}

/** For `moderatoUi({ lazy })`: loads the component on its first render. */
export function lazyComponent<P extends object>(
  load: () => Promise<{ default: ComponentType<P> }>,
): ComponentType<P> {
  const Component = lazy(load) as unknown as ComponentType<P>;
  const Lazy = (props: P) => (
    <Suspense fallback={null}>
      <Component {...props} />
    </Suspense>
  );
  return Lazy;
}
