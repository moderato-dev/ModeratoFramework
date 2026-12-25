import { Card, Heading, Stack, Text } from '@moderato-dev/ui-contracts/components';
import { useEffect, useRef, type ReactNode } from 'react';

export interface AccountLayoutProps {
  /** Name of the app, above the card. */
  appName: string;
  title: string;
  children: ReactNode;
}

/** One card in the middle; a new title moves the focus to the first text field, else to the start of the page, never to the old button. */
export function AccountLayout({ appName, title, children }: AccountLayoutProps) {
  const main = useRef<HTMLElement>(null);
  useEffect(() => {
    document.title = `${title} - ${appName}`;
    const field = main.current?.querySelector<HTMLInputElement>(
      'input:not([readonly], [type="checkbox"])',
    );
    (field ?? main.current)?.focus();
  }, [title, appName]);

  return (
    <main
      ref={main}
      tabIndex={-1}
      style={{ maxWidth: '28rem', margin: '0 auto', padding: '2rem 1rem', outline: 'none' }}
    >
      <Stack gap="lg">
        <Text tone="muted">{appName}</Text>
        <Card>
          <Stack gap="lg">
            <Heading level={1}>{title}</Heading>
            {children}
          </Stack>
        </Card>
      </Stack>
    </main>
  );
}
