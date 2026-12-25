import type { Element, ElementContent } from 'hast';

/** The text inside an element, without its markup. */
export function textOf(node: ElementContent | Element | undefined): string {
  if (node?.type === 'text') {
    return node.value;
  }
  return node?.type === 'element' ? node.children.map(textOf).join('') : '';
}
