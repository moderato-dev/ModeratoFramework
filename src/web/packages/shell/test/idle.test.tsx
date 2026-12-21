import { fireEvent, renderHook } from '@testing-library/react';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { useIdleTimeout } from '../src/idle.js';

const minute = 60_000;

describe('Idle timeout', () => {
  beforeEach(() => {
    vi.useFakeTimers();
  });
  afterEach(() => {
    vi.useRealTimers();
  });

  it('fires after the timeout without activity', () => {
    const onIdle = vi.fn();
    renderHook(() => {
      useIdleTimeout({ timeoutMs: 30 * minute, onIdle });
    });
    vi.advanceTimersByTime(30 * minute - 1);
    expect(onIdle).not.toHaveBeenCalled();
    vi.advanceTimersByTime(1);
    expect(onIdle).toHaveBeenCalledOnce();
  });

  it('restarts on keyboard or pointer activity', () => {
    const onIdle = vi.fn();
    renderHook(() => {
      useIdleTimeout({ timeoutMs: 30 * minute, onIdle });
    });
    vi.advanceTimersByTime(20 * minute);
    fireEvent.keyDown(window);
    vi.advanceTimersByTime(20 * minute);
    fireEvent.pointerDown(window);
    vi.advanceTimersByTime(20 * minute);
    expect(onIdle).not.toHaveBeenCalled();
  });

  it('restarts on activity in another tab', () => {
    const onIdle = vi.fn();
    renderHook(() => {
      useIdleTimeout({ timeoutMs: 30 * minute, onIdle });
    });
    vi.advanceTimersByTime(20 * minute);
    window.dispatchEvent(
      new StorageEvent('storage', { key: 'moderato.lastActivity', newValue: '1' }),
    );
    vi.advanceTimersByTime(20 * minute);
    expect(onIdle).not.toHaveBeenCalled();
  });

  it('is off with a zero timeout and stops when unmounted', () => {
    const onIdle = vi.fn();
    renderHook(() => {
      useIdleTimeout({ timeoutMs: 0, onIdle });
    });
    const { unmount } = renderHook(() => {
      useIdleTimeout({ timeoutMs: minute, onIdle });
    });
    unmount();
    vi.advanceTimersByTime(10 * minute);
    expect(onIdle).not.toHaveBeenCalled();
  });
});
