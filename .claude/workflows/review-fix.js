export const meta = {
  name: 'review-fix',
  description: 'Turn the approved frontend review items into grouped GitHub issues, then fix them in waves via fix-issues',
  whenToUse: 'After a code-review-wizard round: args {base, review, answers, groups:[{key, items, title}], waves:[[key]], open:[{id,ask}]}',
  phases: [
    { title: 'Issues', detail: 'one agent writes one issue per group + decision issues + a tracking issue' },
    { title: 'Fix', detail: 'saved fix-issues workflow: implement, review, fix once, merge per wave' },
  ],
}

const ISSUES = {
  type: 'object',
  properties: {
    created: {
      type: 'array',
      items: {
        type: 'object',
        properties: { key: { type: 'string' }, number: { type: 'integer' } },
        required: ['key', 'number'],
      },
    },
    tracking: { type: 'integer' },
    open: { type: 'array', items: { type: 'integer' } },
  },
  required: ['created', 'tracking', 'open'],
}

phase('Issues')
const plan = await agent(
  `Write GitHub issues for an approved frontend review. Source of truth:
- Review page: ${args.review} (one <section id="..."> per item: Asked, Changed, Round 2/3 bullets, Before/After code). Read only the sections you need (grep -n '<section id=' first).
- Answers: ${args.answers}. Items 4 (storybook-shared) and 7 (browser-support) are approved in their ROUND 3 form.

Create one issue per group (gh issue create), in this order:
${args.groups.map(g => `- key "${g.key}": items ${g.items.join(', ')} — title: ${g.title}`).join('\n')}

Each issue body (short, write-short style: bullets, formulas, no prose):
- "Review items": the item ids + one line each of what Tim decided (the final round).
- "Change": the After sketches condensed to bullets + paths (framework first: packages, templates, skills, generator; sample last). Name the root cause in the framework for sample symptoms.
- "Done when": checkbox list — failing test first; framework + template + skill reference + llms.txt + sample updated per the CLAUDE.md change-impact table; gates to run (name them); docs-check passes.
- Paths: wave 1 (key "rename") moves src/js → src/web (framework) and the app layout to src/web, src/e2e, src/web-features/<name>, src/web-api. Issues of later groups use the NEW paths and say "after #<rename issue>".
Labels: type/* and area/* that exist (gh label list), milestone = the open Phase 2 milestone (gh api repos/{owner}/{repo}/milestones). Title = Conventional Commits line.

Then for each open (undecided) item create one issue labelled type/decision + status/blocked, body = Tim's question + the round-2 options from the page, one line recommendation:
${args.open.map(o => `- ${o.id}: ${o.ask}`).join('\n')}

Finally one tracking issue "chore: frontend review fixes (tracking)" listing waves (${JSON.stringify(args.waves)} with keys replaced by issue numbers) and the decision issues.
Read only what you need; return the schema only.`,
  { label: 'write issues', phase: 'Issues', schema: ISSUES, effort: 'medium' },
)

if (!plan) {
  log('Issue writer failed; nothing implemented')
  return { ok: false }
}

const num = Object.fromEntries(plan.created.map(c => [c.key, c.number]))
const missing = args.groups.filter(g => !num[g.key]).map(g => g.key)
if (missing.length) {
  log(`No issue for ${missing.join(', ')}; stopping before implementation`)
  return { ok: false, plan }
}

const waves = args.waves.map(w => w.map(k => num[k]))
log(`Tracking #${plan.tracking}; waves ${JSON.stringify(waves)}; decisions ${plan.open.map(n => '#' + n).join(' ')}`)

phase('Fix')
const results = await workflow('fix-issues', { base: args.base, waves })

return { plan, waves, results }