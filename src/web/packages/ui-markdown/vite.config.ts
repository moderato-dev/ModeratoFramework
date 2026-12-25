import { fileURLToPath } from 'node:url';
import react from '@vitejs/plugin-react';
import { defineConfig } from 'vite';

const here = (path: string) => fileURLToPath(new URL(path, import.meta.url));

export default defineConfig({
  plugins: [react()],
  css: { modules: { generateScopedName: 'mdr-[local]-[hash:base64:5]' } },
  build: {
    lib: {
      entry: here('./src/index.ts'),
      formats: ['es'],
      cssFileName: 'styles',
    },
    rolldownOptions: {
      external: [
        /^react(\/|$)/,
        /^react-dom(\/|$)/,
        /^(react-markdown|remark-gfm|mermaid)$/,
        /^shiki\//,
        /^@milkdown\//,
        /^@moderato-dev\//,
      ],
      // One file per component: the highlighter and Mermaid stay apart, loaded when a text needs them.
      output: {
        preserveModules: true,
        preserveModulesRoot: here('./src'),
        entryFileNames: '[name].js',
      },
    },
    sourcemap: true,
    emptyOutDir: true,
  },
});
