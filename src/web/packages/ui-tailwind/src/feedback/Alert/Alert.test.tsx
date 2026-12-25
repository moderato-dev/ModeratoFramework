import { Alert, Button } from '@moderato-dev/ui-contracts/components';
import { screen } from '@testing-library/react';
import { userEvent } from '@testing-library/user-event';
import { useState } from 'react';
import { afterEach, describe, expect, it, vi } from 'vitest';
import { renderUi } from '../../testing/render.js';

describe('Alert', () => {
  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('a static alert is not a live region', () => {
    renderUi(
      <Alert tone="danger" live="off">
        Notice
      </Alert>,
    );
    expect(screen.queryByRole('alert')).not.toBeInTheDocument();
  });

  it('comes into view for each new failure, not for another render, and leaves the focus', async () => {
    const scroll = vi.spyOn(Element.prototype, 'scrollIntoView');
    function Page() {
      const [failure, setFailure] = useState<Error>();
      const [, setRenders] = useState(0);
      return (
        <>
          {failure ? (
            <Alert tone="danger" scrollIntoViewFor={failure} testId="failure">
              The server cannot be reached.
            </Alert>
          ) : null}
          <Button
            testId="save"
            onPress={() => {
              setFailure(new Error('offline'));
            }}
          >
            Save
          </Button>
          <Button
            testId="render"
            onPress={() => {
              setRenders((n) => n + 1);
            }}
          >
            Render
          </Button>
        </>
      );
    }
    renderUi(<Page />);

    await userEvent.click(screen.getByTestId('save'));
    expect(screen.getByTestId('save')).toHaveFocus();
    await userEvent.click(screen.getByTestId('render'));
    expect(scroll).toHaveBeenCalledExactlyOnceWith({ block: 'nearest' });
    expect(scroll.mock.contexts[0]).toBe(screen.getByTestId('failure'));

    await userEvent.click(screen.getByTestId('save'));
    expect(scroll).toHaveBeenCalledTimes(2);
  });

  it('stays where it is without a failure to answer', () => {
    const scroll = vi.spyOn(Element.prototype, 'scrollIntoView');
    renderUi(<Alert tone="danger">Notice</Alert>);
    expect(scroll).not.toHaveBeenCalled();
  });
});
