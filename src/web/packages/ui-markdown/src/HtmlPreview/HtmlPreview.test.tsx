import { HtmlPreview } from '@moderato-dev/ui-markdown-contracts/components';
import { screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import { renderUi } from '../testing/render.js';

describe('An HTML preview', () => {
  it('shows the document in a named frame that can do nothing', () => {
    renderUi(<HtmlPreview title="Preview" html="<p>Hello</p>" testId="preview" />);

    const frame = screen.getByTitle('Preview');
    expect(frame).toHaveAttribute('sandbox', '');
    expect(frame).toHaveAttribute('srcdoc', '<p>Hello</p>');
  });
});
