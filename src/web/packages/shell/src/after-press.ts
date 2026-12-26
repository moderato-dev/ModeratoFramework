let isPressed = false;

if (typeof document !== 'undefined') {
  const track = (event: PointerEvent) => {
    isPressed = event.type === 'pointerdown' && event.button === 0;
  };
  document.addEventListener('pointerdown', track, true);
  document.addEventListener('pointerup', track, true);
  document.addEventListener('pointercancel', track, true);
}

// A message shown between press and release moves the page, and the browser then sends no click.
// `run` waits for that click and still comes before its target.
export function afterPress(run: () => void): void {
  if (!isPressed) {
    run();
    return;
  }
  const waiting = new AbortController();
  const finish = () => {
    if (!waiting.signal.aborted) {
      waiting.abort();
      run();
    }
  };
  const released = () => setTimeout(finish);
  const options = { capture: true, signal: waiting.signal };
  document.addEventListener('click', finish, options);
  document.addEventListener('pointerup', released, options);
  document.addEventListener('pointercancel', released, options);
}
