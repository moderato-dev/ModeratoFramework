import type { HtmlPreviewProps } from '@moderato-dev/ui-markdown-contracts';
import styles from './HtmlPreview.module.css';

/** `sandbox=""` turns off scripts, forms, links and access to the app. */
export function HtmlPreview({ title, html, testId }: HtmlPreviewProps) {
  return (
    <iframe className={styles.frame} title={title} srcDoc={html} sandbox="" data-testid={testId} />
  );
}
