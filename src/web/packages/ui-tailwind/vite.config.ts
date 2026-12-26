import { copyFileSync, globSync, mkdirSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import tailwindcss from '@tailwindcss/vite';
import react from '@vitejs/plugin-react';
import { defineConfig, type Plugin } from 'vite';

const here = (path: string) => fileURLToPath(new URL(path, import.meta.url));

// Apps `@reference '@moderato-dev/ui-tailwind/theme.css'` in their own CSS modules, and import one style.
const copyTheme = (): Plugin => ({
  name: 'moderato-copy-theme',
  apply: 'build',
  closeBundle() {
    mkdirSync(here('./dist/styles'), { recursive: true });
    copyFileSync(here('./src/styles/theme.css'), here('./dist/theme.css'));
    for (const style of globSync('*.css', {
      cwd: here('./src/styles'),
      exclude: ['index.css', 'theme.css'],
    })) {
      copyFileSync(here(`./src/styles/${style}`), here(`./dist/styles/${style}`));
    }
  },
});

export default defineConfig({
  plugins: [react(), tailwindcss(), copyTheme()],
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
        /^react-aria-components(\/|$)/,
        /^@internationalized\//,
        /^uqr$/,
        /^@tanstack\//,
        /^@moderato-dev\//,
      ],
      // One file per component: an app loads a component with the page that uses it.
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
