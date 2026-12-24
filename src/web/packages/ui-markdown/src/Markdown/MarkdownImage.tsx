import type { JSX } from 'react';
import type { ExtraProps } from 'react-markdown';

/** Loads when it comes into view, and does not tell the other site which page shows it. */
export function MarkdownImage({ src, alt, title }: JSX.IntrinsicElements['img'] & ExtraProps) {
  if (!src) {
    return alt;
  }
  return (
    <img src={src} alt={alt ?? ''} title={title} loading="lazy" referrerPolicy="no-referrer" />
  );
}
