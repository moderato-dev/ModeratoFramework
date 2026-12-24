import { useUiEnvironment, type AppFrameProps } from '@moderato-dev/ui-contracts';
import { useRef } from 'react';
import styles from '../layout.module.css';

export function AppFrame({
  navigation,
  navigationLabel,
  actions,
  children,
  testId,
}: AppFrameProps) {
  const { messages } = useUiEnvironment();
  const main = useRef<HTMLElement>(null);
  return (
    <div className={styles['app-frame']} data-testid={testId}>
      <a
        href="#main"
        className={styles['app-frame__skip']}
        onClick={(event) => {
          // The router owns the URL: move the focus without a `#main` in it.
          event.preventDefault();
          main.current?.focus();
        }}
      >
        {messages.appFrame.skipToContent}
      </a>
      <header className={styles['app-frame__header']}>
        <div className={styles['app-frame__bar']}>
          <nav
            aria-label={navigationLabel}
            className={styles['app-frame__navigation']}
            data-testid="navigation"
          >
            {navigation}
          </nav>
          {actions ? <div className={styles['app-frame__actions']}>{actions}</div> : null}
        </div>
      </header>
      <main ref={main} id="main" tabIndex={-1} className={styles['app-frame__main']}>
        {children}
      </main>
    </div>
  );
}
