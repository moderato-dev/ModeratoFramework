import { copyFileSync, mkdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig, type Plugin } from 'vite';

const here = (path: string) => fileURLToPath(new URL(path, import.meta.url));

/** Ships the token source so apps can `@reference '@moderato-dev/ui-tailwind/theme.css'` in their own CSS modules. */
const copyTheme = (): Plugin => ({
  name: 'moderato-copy-theme',
  apply: 'build',
  closeBundle() {
    mkdirSync(here('./dist'), { recursive: true });
    copyFileSync(here('./src/styles/theme.css'), here('./dist/theme.css'));
  },
});

export default defineConfig({
  plugins: [react(), tailwindcss(), copyTheme()],
  css: { modules: { generateScopedName: 'mdr-[local]-[hash:base64:5]' } },
  build: {
    lib: {
      entry: here('./src/index.ts'),
      formats: ['es'],
      fileName: 'index',
      cssFileName: 'styles',
    },
    rolldownOptions: {
      external: [
        /^react(\/|$)/,
        /^react-dom(\/|$)/,
        /^react-aria-components(\/|$)/,
        /^@internationalized\//,
        /^@tanstack\//,
        /^@moderato-dev\//,
      ],
    },
    sourcemap: true,
    emptyOutDir: true,
  },
});
