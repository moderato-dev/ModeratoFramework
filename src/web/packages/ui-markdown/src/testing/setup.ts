import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/react';
import { afterEach } from 'vitest';

afterEach(cleanup);

// jsdom has no layout: ProseMirror (MarkdownEditor) asks where things are on screen.
if (typeof document !== 'undefined') {
  const noRects = Object.assign([], { item: () => null }) as unknown as DOMRectList;
  Object.assign(document, { elementFromPoint: () => null });
  Object.assign(Element.prototype, { getClientRects: () => noRects });
  Object.assign(Range.prototype, {
    getClientRects: () => noRects,
    getBoundingClientRect: () => new DOMRect(),
  });
}
