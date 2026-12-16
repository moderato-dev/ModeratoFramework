// Pure parts of the skill evals (scripts/evals.mjs, claude/EVALS.md): read a run's usage, judge it, pick runs, report.

/** No workflow run may exceed this many Claude runs, whatever cap is asked for (subscription limits are shared). */
export const HARD_MAX_RUNS = 24;

const zeroTokens = () => ({ input: 0, output: 0, cacheCreation: 0, cacheRead: 0, total: 0 });

const findResult = (text) => {
  let json;
  try { json = JSON.parse(text); } catch { return undefined; }
  const items = Array.isArray(json) ? json : [json];
  return items.findLast((m) => m?.type === 'result');
};

/** Usage of one `claude -p --output-format json` run; summed over every model (subagents included) when reported per model. */
export function parseRun(text) {
  const r = findResult(text);
  if (!r) return { status: 'no-output', isError: true, tokens: zeroTokens(), costUsd: null, durationMs: null, turns: null, models: [], result: '' };
  const tokens = zeroTokens();
  const perModel = Object.values(r.modelUsage ?? {});
  if (perModel.length)
    for (const m of perModel) {
      tokens.input += m.inputTokens ?? 0;
      tokens.output += m.outputTokens ?? 0;
      tokens.cacheCreation += m.cacheCreationInputTokens ?? 0;
      tokens.cacheRead += m.cacheReadInputTokens ?? 0;
    }
  else {
    const u = r.usage ?? {};
    Object.assign(tokens, { input: u.input_tokens ?? 0, output: u.output_tokens ?? 0, cacheCreation: u.cache_creation_input_tokens ?? 0, cacheRead: u.cache_read_input_tokens ?? 0 });
  }
  tokens.total = tokens.input + tokens.output + tokens.cacheCreation + tokens.cacheRead;
  return {
    status: r.subtype ?? 'unknown',
    isError: Boolean(r.is_error),
    tokens,
    costUsd: r.total_cost_usd ?? null,
    durationMs: r.duration_ms ?? null,
    turns: r.num_turns ?? null,
    models: Object.keys(r.modelUsage ?? {}),
    result: typeof r.result === 'string' ? r.result : '',
  };
}

/** The `+` lines of a unified diff (new file paths included as `+++ b/...`). */
export const addedLines = (diff) => diff.split(/\r?\n/).filter((l) => l.startsWith('+')).join('\n');

/** Deterministic checks: each is a regex that must (or with `absent`, must not) match the added lines or the final answer. */
export function judge(evalDef, { diff, result }) {
  const subjects = { added: addedLines(diff), result };
  const failed = evalDef.checks
    .filter((c) => new RegExp(c.match, c.flags ?? '').test(subjects[c.in]) === Boolean(c.absent))
    .map((c) => c.why);
  return { pass: failed.length === 0, failed };
}

/** The runs of one workflow run: all or `only` (comma-separated ids), with the plugins, and without them when `compare`. */
export function selectRuns(evals, { only = '', compare = false, max }) {
  if (max > HARD_MAX_RUNS) throw new Error(`cap ${max} is above the hard maximum of ${HARD_MAX_RUNS}`);
  const wanted = only.split(',').map((s) => s.trim()).filter(Boolean);
  for (const id of wanted) if (!evals.some((e) => e.id === id)) throw new Error(`unknown eval: ${id}`);
  const picked = wanted.length ? evals.filter((e) => wanted.includes(e.id)) : evals;
  const runs = picked.flatMap((e) => (compare ? ['plugins', 'none'] : ['plugins']).map((variant) => ({ eval: e, variant })));
  if (runs.length > max) throw new Error(`${runs.length} runs exceed the cap of ${max}`);
  return runs;
}

export function validateEvals(evals) {
  const errors = [];
  const seen = new Set();
  for (const e of evals) {
    if (seen.has(e.id)) errors.push(`duplicate id ${e.id}`);
    seen.add(e.id);
    for (const field of ['id', 'skill', 'prompt', 'expect']) if (!e[field]) errors.push(`${e.id}: ${field} missing`);
    if (!e.checks?.length) errors.push(`${e.id}: no checks`);
    (e.checks ?? []).forEach((c, i) => {
      const at = `${e.id}: check ${i + 1}`;
      if (!['added', 'result'].includes(c.in)) errors.push(`${at} in must be added or result`);
      try { new RegExp(c.match, c.flags ?? ''); } catch { errors.push(`${at} has an invalid regex`); }
      if (!c.why) errors.push(`${at} why missing`);
    });
  }
  return errors;
}

const usd = (n) => (n == null ? '-' : n.toFixed(2));

/** Markdown for the job summary. Cost is the list price Claude Code reports; on a subscription nothing is billed per run. */
export function renderSummary(report) {
  const rows = report.runs.map((r) => {
    const verdict = r.pass ? 'pass' : `fail: ${r.failed.join('; ') || 'run error'} (${r.status})`;
    const t = r.tokens;
    return `| ${r.id} | ${r.skill} | ${r.variant} | ${verdict} | ${t.total} | ${t.input} | ${t.output} | ${t.cacheCreation} | ${t.cacheRead} | ${usd(r.costUsd)} | ${Math.round((r.durationMs ?? 0) / 1000)}s | ${r.turns ?? '-'} |`;
  });
  const passed = report.runs.filter((r) => r.pass).length;
  const tokens = report.runs.reduce((s, r) => s + r.tokens.total, 0);
  const cost = report.runs.reduce((s, r) => s + (r.costUsd ?? 0), 0);
  return [
    '## Skill evals',
    '',
    `${passed}/${report.runs.length} passed, ${tokens} tokens, $${usd(cost)} list price. Claude Code ${report.claudeVersion}, commit ${report.commit}, started ${report.startedAt}.`,
    '',
    '| Eval | Skill | Plugins | Verdict | Tokens | Input | Output | Cache write | Cache read | Cost $ | Duration | Turns |',
    '|-|-|-|-|-|-|-|-|-|-|-|-|',
    ...rows,
    '',
  ].join('\n');
}
