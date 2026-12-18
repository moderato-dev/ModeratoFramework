import { defineConfig } from 'vitest/config';

// Rendering a feature runs orval: slow under a parallel turbo run.
export default defineConfig({ test: { environment: 'node', testTimeout: 60_000 } });
