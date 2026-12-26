import '@testing-library/jest-dom/vitest';
import { cleanup, configure } from '@testing-library/react';
import { afterEach } from 'vitest';

afterEach(cleanup);

// The first lazy page of a run needs longer than the default second to load.
configure({ asyncUtilTimeout: 8000 });
