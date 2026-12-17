// Per-phase wall clock for the slow smoke scripts (#128): shows where the minutes go.

/** 4s, 2m06s. */
export function formatDuration(ms) {
  const seconds = Math.round(ms / 1000);
  if (seconds < 60) return `${seconds}s`;
  return `${Math.floor(seconds / 60)}m${String(seconds % 60).padStart(2, '0')}s`;
}

/** A phase runs from its start() to the next start() or stop(). `now` returns milliseconds. */
export function phaseTimer(now = () => performance.now()) {
  const done = [];
  let current;
  const end = (at) => {
    if (current) done.push({ name: current.name, ms: at - current.at });
    current = undefined;
  };
  return {
    start(name) {
      const at = now();
      end(at);
      current = { name, at };
    },
    stop() {
      if (current) end(now());
    },
    phases: () => done.map((p) => ({ ...p })),
    summary() {
      const rows = [...done.map((p) => [formatDuration(p.ms), p.name]), [formatDuration(done.reduce((sum, p) => sum + p.ms, 0)), 'total']];
      const width = Math.max(...rows.map(([d]) => d.length));
      return ['Phase durations:', ...rows.map(([d, name]) => `  ${d.padStart(width)}  ${name}`)].join('\n');
    },
  };
}
