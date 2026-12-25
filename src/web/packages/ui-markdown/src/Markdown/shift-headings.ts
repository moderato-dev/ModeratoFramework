import type { Element, Root } from 'hast';

const maxHeadingLevel = 6;

/** Rehype plugin: `<h1>` becomes `<h{1 + by}>`, down to `<h6>`. */
export function shiftHeadings(by: number) {
  const shift = (parent: Root | Element) => {
    for (const node of parent.children) {
      if (node.type !== 'element') {
        continue;
      }
      const level = /^h([1-6])$/.exec(node.tagName)?.[1];
      if (level) {
        node.tagName = `h${Math.min(maxHeadingLevel, Number(level) + by)}`;
      }
      shift(node);
    }
  };
  return shift;
}
