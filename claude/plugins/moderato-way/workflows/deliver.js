export const meta = {
  name: 'deliver',
  description: 'Deliver one release: plan its ready issues, implement and review them, run the release gates, merge to main, publish and probe',
  whenToUse: 'After refining a release with the owner. args: .claude/way.json + {milestone, pluginRoot, dryRun}',
  phases: [
    { title: 'Plan', detail: 'ready issues by priority and blockers, in waves of at most 2' },
    { title: 'Build', detail: 'fix-issues: implement, review, fix, merge' },
    { title: 'Gates', detail: 'full release gates on the release branch' },
    { title: 'Release', detail: 'pull request to main, publish, probe' },
  ],
}

const { milestone, pluginRoot, dryRun = true, lessons, mergeGates, releaseGates = [], release = null } = args || {}
if (!milestone || !pluginRoot) throw new Error('args.milestone and args.pluginRoot are required')

const base = args.base || 'feature/' + milestone.split(' ')[0]

const PLAN = {
  type: 'object',
  properties: {
    waves: { type: 'array', items: { type: 'array', items: { type: 'integer' } } },
    skipped: { type: 'array', items: { type: 'string' } },
  },
  required: ['waves', 'skipped'],
}

const GATES = {
  type: 'object',
  properties: {
    green: { type: 'boolean' },
    ran: { type: 'array', items: { type: 'string' } },
    failures: { type: 'array', items: { type: 'string' } },
  },
  required: ['green', 'ran', 'failures'],
}

const RELEASE = {
  type: 'object',
  properties: {
    merged: { type: 'boolean' },
    version: { type: 'string' },
    probed: { type: 'boolean' },
    notes: { type: 'string' },
  },
  required: ['merged', 'version', 'probed', 'notes'],
}

phase('Plan')
const plan = await agent(
  `Plan release "${milestone}" (gh issue list --milestone "${milestone}" --state open --limit 200; priority = the GitHub issue field Priority, via gh api repos/{owner}/{repo}/issues/<n>/issue-field-values; blockers via .../dependencies/blocked_by).
Take only issues labelled status/ready or status/in-progress. Skip type/decision, status/blocked, status/implemented, tracking issues and issues blocked by an open issue that is not earlier in this plan.
Order by priority, then dependencies. Waves of at most 2 issues that will not touch the same files; a repository-wide sweep is alone and last.
Read only; change nothing. skipped = "#n reason".`,
  { label: 'plan', phase: 'Plan', schema: PLAN })

if (!plan) return { ok: false, why: 'planning failed' }
log(`${plan.waves.flat().length} issues in ${plan.waves.length} waves; ${plan.skipped.length} skipped`)
if (dryRun || !plan.waves.length) return { dryRun, base, ...plan }

const branch = await agent(
  `Make sure origin/${base} exists: if not, create it from origin/main and push it. Do not switch the main checkout's branch. Return "ok" or the error.`,
  { label: 'release branch', phase: 'Plan' })
if (!branch || !branch.trim().startsWith('ok')) return { ok: false, why: `release branch: ${branch}` }

phase('Build')
const built = await workflow({ scriptPath: `${pluginRoot}/workflows/fix-issues.js` }, { base, waves: plan.waves, lessons, mergeGates })
const open = plan.waves.flat().filter(n => !built.some(r => r.n === n && r.merged))
if (open.length) return { ok: false, why: 'not all issues merged; nothing released', open, built }

phase('Gates')
const gates = await agent(
  `Release gates for ${base}. Work in a fresh worktree of origin/${base}; long commands in the background to a log, then grep it.
Run each, in order, and wait for dispatched workflows to finish (gh run watch):
${releaseGates.map(g => '- ' + g).join('\n')}
green only when every gate ran and passed; a skipped gate is a failure. For each failure file one issue (priority Urgent, milestone "${milestone}", status/ready) with the log excerpt. Fix nothing.`,
  { label: 'release gates', phase: 'Gates', isolation: 'worktree', schema: GATES })
if (!gates || !gates.green) return { ok: false, why: 'gates not green; nothing released', gates, built }

phase('Release')
const shipped = await agent(
  `Release "${milestone}" from ${base}; the owner approved merging to main and publishing previews on green gates.
1. gh pr create --base main --head ${base} (title: Conventional Commits, body: the issues, what ran, what did not). Wait for its checks; anything red: stop, merged=false.
2. gh pr merge --merge.
3. ${release ? release : 'No publish for this repository: version="none", probed=false.'}
Never publish a stable release. A failed publish or probe: file an Urgent issue, report it in notes.
Then comment the result on the milestone's tracking issue, or on each issue when there is none. Do not close issues.`,
  { label: 'release', phase: 'Release', schema: RELEASE })

return { ok: !!(shipped && shipped.merged), shipped, gates, built }
