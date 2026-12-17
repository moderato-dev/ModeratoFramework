import { createRoute } from '@tanstack/react-router';
import { useQuery } from '@tanstack/react-query';
import { render, screen } from '@testing-library/react';
import type { UiComponents } from '@moderato-dev/ui-contracts';
import type { ReactNode } from 'react';
import { describe, expect, it } from 'vitest';
import { appApi, defineFeature, rootRoute, usePermission } from '../src/index.js';
import { testApp } from '../src/testing.js';
import { testComponents } from './ui.js';

type Paths = {
  '/api/greeting': { get: { responses: { 200: { content: { 'application/json': { text: string } } } } } };
};
const api = appApi<Paths>();

function Greeting() {
  const { data } = useQuery({ queryKey: ['greeting'], queryFn: () => api.get('/api/greeting') });
  const canEdit = usePermission('greeting.edit');
  return (
    <p>
      {data?.text} {canEdit ? '(editable)' : ''}
    </p>
  );
}

const feature = defineFeature({
  id: 'greeting',
  routes: [createRoute({ getParentRoute: () => rootRoute, path: '/', component: Greeting })],
});
const components = {
  ...testComponents,
  ToastProvider: ({ children }: { children: ReactNode }) => children,
} as unknown as UiComponents;

describe('testApp', () => {
  it('renders a feature in the real shell with a fake API and user; API paths reach the fake as the OpenAPI document has them', async () => {
    const fetch = (request: Request) =>
      Promise.resolve(Response.json({ text: `Hello from ${new URL(request.url).pathname}` }));
    render(testApp({ features: [feature], components, fetch, user: { permissions: ['greeting.edit'] } }).element);
    expect(await screen.findByText('Hello from /api/greeting (editable)')).toBeInTheDocument();
  });
});
