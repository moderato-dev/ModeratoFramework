export const meta = {
  name: 'deliver',
  description: 'Deliver one release: plan its ready issues, implement and review them, test them in the running app, run the release gates, merge to main, publish and probe',
  whenToUse: 'After refining a release with the owner. args: .claude/way.json + {milestone, pluginRoot, evidence, verify, dryRun}',
  phases: [
    { title: 'Plan', detail: 'ready issues by priority and blockers, in waves of at most 2' },
    { title: 'Build', detail: 'fix-issues: implement, review, fix, merge' },
    { title: 'Test', detail: 'a tester uses the running app, takes screenshots, files what fails' },
    { title: 'Gates', detail: 'full release gates on the release branch' },
    { title: 'Release', detail: 'pull request to main, publish, probe' },
  ],
}

const { milestone, pluginRoot, dryRun = true, lessons, mergeGates, releaseGates = [], release = null, runApp = null, evidence, verify = [], passed = [] } = args || {}
if (!milestone || !pluginRoot || !evidence) throw new Error('args.milestone, args.pluginRoot and args.evidence (absolute folder for progress and screenshots) are required')

const base = args.base || 'feature/' + milestone.split(' ')[0]

const PLAN = {
  type: 'object',
  properties: {
    waves: { type: 'array', items: { type: 'array', items: { type: 'integer' } } },
    merged: { type: 'array', items: { type: 'integer' } },
    skipped: { type: 'array', items: { type: 'string' } },
  },
  required: ['waves', 'merged', 'skipped'],
}

const TESTED = {
  type: 'object',
  properties: {
    results: {
      type: 'array',
      items: {
        type: 'object',
        properties: {
          n: { type: 'integer' },
          verdict: { type: 'string', enum: ['pass', 'fail', 'not-tested'] },
          title: { type: 'string' },
          how: { type: 'string' },
          shots: { type: 'array', items: { type: 'object', properties: { file: { type: 'string' }, alt: { type: 'string' } }, required: ['file', 'alt'] } },
          bug: { type: 'integer' },
        },
        required: ['n', 'verdict', 'title', 'how', 'shots'],
      },
    },
  },
  required: ['results'],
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
Take only issues labelled status:ready or status:in-progress. Skip type:decision, status:blocked, status:implemented, tracking issues and issues blocked by an open issue that is not earlier in this plan.
Order by priority, then dependencies. Waves of at most 2 issues that will not touch the same files; a repository-wide sweep is alone: first when Urgent, else last.
merged = this milestone's open issues labelled status:implemented (built and merged in an earlier run, not closed yet), tracking issues left out.
Read only; change nothing. skipped = "#n reason".`,
  { label: 'plan', phase: 'Plan', schema: PLAN })

if (!plan) return { ok: false, why: 'planning failed' }
log(`${plan.waves.flat().length} issues in ${plan.waves.length} waves; ${plan.skipped.length} skipped`)
if (dryRun || !(plan.waves.length || plan.merged.length)) return { dryRun, base, ...plan }
if (!releaseGates.length) throw new Error('args.releaseGates is empty: nothing would prove the release')

const branch = await agent(
  `Make sure origin/${base} exists: if not, create it from origin/main and push it. Do not switch the main checkout's branch. Return "ok" or the error.`,
  { label: 'release branch', phase: 'Plan' })
if (!branch || !branch.trim().startsWith('ok')) return { ok: false, why: `release branch: ${branch}` }

phase('Build')
const built = !plan.waves.length ? [] : await workflow({ scriptPath: `${pluginRoot}/workflows/fix-issues.js` }, { base, waves: plan.waves, lessons, mergeGates, progress: `${evidence}/progress.log` })
const open = plan.waves.flat().filter(n => !built.some(r => r.n === n && r.merged))
if (open.length) return { ok: false, why: 'not all issues merged; nothing released', open, built }

phase('Test')
const test = (numbers, backlog) => agent(
  `You are the tester for ${base}: independent, you did not build this. Test what each issue promises: ${numbers.map(n => '#' + n).join(' ')} (gh issue view <n>).
Work in this worktree, detached on origin/${base} (git fetch origin first). ${runApp || ''}
- Behaviour a user can see: use the running app in a browser (Playwright), as a user would, including one wrong input or edge case. Screenshot the result at deviceScaleFactor 2 (JPEG, quality 80) into ${evidence}/shots/<n>-<what>.jpg. Look at every screenshot before you keep it: it must show what the alt text says.
- Everything else (package, analyzer, script, docs): run it the way a consumer would and note the command and what it printed. No screenshot needed, never a made-up one.
- Unit tests that pass are not a test of the behaviour. Could not check it: not-tested, with the reason in how.
- fail: no new issue. Comment on the issue itself: steps, expected, actual, screenshot name; replace status:implemented by status:ready so the next run fixes it there; return its own number as bug. ${backlog ? 'An earlier issue: also put it in milestone "' + milestone + '".' : ''} A new issue only for a defect that belongs to none of these issues (type:bug, status:ready, same milestone). Fix nothing.
- pass: comment on the issue what you did and saw, one or two lines, and add label status:tested. Do not close it.
title = the outcome for a user in plain words, no issue number. shots.file = the file name only.
Stop every process you started, drop databases you made, delete build output of this worktree. Long commands to a log, then grep.`,
  { label: `test ${numbers.map(n => '#' + n).join(' ')}`.slice(0, 60), phase: 'Test', isolation: 'worktree', schema: TESTED })

const testAll = async (numbers, backlog) => {
  const results = []
  for (let i = 0; i < numbers.length; i += 8) {
    const batch = numbers.slice(i, i + 8)
    const report = await test(batch, backlog)
    for (const n of batch)
      results.push((report && report.results.find(r => r.n === n)) || { n, verdict: 'not-tested', title: '', how: 'no report from the tester', shots: [] })
  }
  return results
}

// Also what an earlier run merged but could not release: it blocks and closes like this run's issues.
// passed: the tester passed them in an earlier run of this release and nothing changed them since; not tested again, closed with the rest.
const delivered = [...new Set([...plan.merged, ...plan.waves.flat()])].filter(n => !passed.includes(n))
const tested = await testAll(delivered, false)
const failed = tested.filter(r => r.verdict !== 'pass')
if (failed.length) return { ok: false, why: 'the tester did not pass every issue; nothing released', failed, tested, built }

const backlog = await testAll(verify.filter(n => !delivered.includes(n)), true)
log(`tested ${tested.length} new and ${backlog.length} earlier issues; earlier not passed: ${backlog.filter(r => r.verdict !== 'pass').map(r => '#' + r.n).join(' ') || 'none'}`)

phase('Gates')
const gates = await agent(
  `Release gates for ${base}. Work in a fresh worktree of origin/${base}; long commands in the background to a log, then grep it.
Run each, in order, and wait for dispatched workflows to finish (gh run watch):
${releaseGates.map(g => '- ' + g).join('\n')}
green only when every gate ran and passed; a skipped gate is a failure. For each failure comment the log excerpt on the issue whose change caused it (git log) and replace its status:implemented by status:ready; a new issue (priority Urgent, milestone "${milestone}", status:ready) only when no issue of this release caused it. Fix nothing.`,
  { label: 'release gates', phase: 'Gates', isolation: 'worktree', schema: GATES })
if (!gates || !gates.green || gates.failures.length) return { ok: false, why: 'gates not green; nothing released', gates, tested, backlog, built }

phase('Release')
const shipped = await agent(
  `Release "${milestone}" from ${base}; the owner approved merging to main and publishing previews on green gates.
1. gh pr create --base main --head ${base} (title: Conventional Commits, body: the issues as plain references without closing keywords (Closes, Fixes, Resolves), what ran, what did not). Wait for its checks; anything red: stop, merged=false.
2. gh pr merge --merge.
3. ${release ? release : 'No publish for this repository: version="none", probed=false.'}
Never publish a stable release. A failed publish or probe: file an Urgent issue, report it in notes.
4. Only when merged: close these issues, all passed by the tester (the owner accepts later): ${[...passed, ...[...tested, ...backlog].filter(r => r.verdict === 'pass').map(r => r.n)].map(n => '#' + n).join(' ')}. Close no other issue.
Then comment the result on the milestone's tracking issue when there is one.`,
  { label: 'release', phase: 'Release', schema: RELEASE })

return { ok: !!(shipped && shipped.merged && (!release || shipped.probed)), shipped, gates, tested, backlog, built }
