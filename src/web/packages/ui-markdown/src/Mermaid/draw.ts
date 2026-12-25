import { createMermaid } from 'mermaid';

export interface Drawing {
  svg: string;
  /** The title in the source (`accTitle:`), else the words in the drawing. */
  name: string;
}

const mermaid = createMermaid();
mermaid.initialize({
  securityLevel: 'strict',
  linkSchemes: [],
  // The source of a diagram may come from anyone: it cannot set these.
  secure: ['theme', 'themeVariables', 'themeCSS', 'look', 'fontFamily', 'fontSize'],
});

/** Draws a diagram; throws when the source is not valid. */
export async function draw(id: string, source: string, isDark: boolean): Promise<Drawing> {
  const theme = isDark ? 'dark' : 'default';
  const { svg } = await mermaid.render(id.replace(/\W/g, ''), source, { config: { theme } });
  const root = new DOMParser().parseFromString(svg, 'image/svg+xml').documentElement;
  // The diagram is one image: a link in it cannot be reached by keyboard.
  for (const link of root.querySelectorAll('a')) {
    link.replaceWith(...link.childNodes);
  }
  const words = [...root.querySelectorAll('text')].map((text) => text.textContent);
  return { svg: root.outerHTML, name: root.querySelector('title')?.textContent ?? words.join(' ') };
}
