export const meta = {
  name: 'fix-issues',
  description: 'Fix GitHub issues in waves: implement in a worktree, independent review, fix once, merge into the phase branch',
  whenToUse: 'A planned set of decided issues (e.g. #219 tracking list). args: {base: "feature/<release>", waves: [[215,217],[214]], lessons, mergeGates, progress}',
  phases: [
    { title: 'Implement', detail: 'one worktree agent per issue, with tests' },
    { title: 'Review', detail: 'independent reviewer reads the diff against the issue' },
    { title: 'Fix', detail: 'one fix round on review findings, then re-review' },
    { title: 'Merge', detail: 'serial merge into the base branch, issue status' },
  ],
}

const base = (args && args.base) || 'feature/phase-2'
const waves = (args && args.waves) || []
const mergeOnly = (args && args.mergeOnly) || []
const rebaseFirst = (args && args.rebase) || []
const repair = (args && args.repair) || []
const lessons = (args && args.lessons) || '.claude/workflows/review-lessons.md'
const mergeGates = (args && args.mergeGates) || ['dotnet build Moderato.slnx', 'node scripts/docs-check.mjs', 'node --test "scripts/tests/*.test.mjs"']
const progress = args && args.progress
const tell = what => progress ? `\n${what}: append one line to ${progress} (create it when missing). Plain words a product owner understands, what it does for a user, under 140 characters, no issue number.` : ''
const branches = Object.assign({}, (args && args.branches) || {})
const br = n => branches[n] || 'fix/' + n

const IMPL = {
  type: 'object',
  properties: {
    branch: { type: 'string' },
    pushed: { type: 'boolean' },
    ran: { type: 'array', items: { type: 'string' } },
    notRun: { type: 'array', items: { type: 'string' } },
    summary: { type: 'string' },
  },
  required: ['branch', 'pushed', 'ran', 'notRun', 'summary'],
}

const REVIEW = {
  type: 'object',
  properties: {
    approve: { type: 'boolean' },
    findings: { type: 'array', items: { type: 'string' } },
  },
  required: ['approve', 'findings'],
}

const MERGE = {
  type: 'object',
  properties: {
    merged: { type: 'boolean' },
    conflict: { type: 'boolean' },
    reason: { type: 'string' },
  },
  required: ['merged', 'conflict', 'reason'],
}

const lean = `Token rules: read only what the task needs; long builds/tests run in the background to a log file, then grep it; inner loop = affected projects only (docs/MAINTAINING.md); final answer = the schema, short strings, no prose. Before pushing, self-check against ${lessons}. Disk is small: if you worked in a worktree under .claude/worktrees, delete its build output before returning (rm -rf artifacts samples/Ticketing/artifacts and every node_modules inside that worktree); never delete in the main checkout.`

const implement = n => agent(
  `Implement GitHub issue #${n} (gh issue view ${n}). Branch fix/${n}, worked on detached: git fetch origin && git checkout --detach origin/${base}. If origin/fix/${n} already exists it holds unfinished, unreviewed work: check that out detached instead, merge origin/${base} into it and check everything on it.
Follow the issue's "Done when" list fully. Tests: new behaviour has good tests, in any order; a bug fix: show once that its test fails without the fix (one line on the issue); docs, moves and clean-up: no new test. Update the framework everywhere it applies (skills + checklist, templates, Banking snippets via node scripts/snippets.mjs, docs, sample) per the CLAUDE.md change-impact table.
Run the gates that table names for what you changed (affected ones only). Report anything not run as notRun.
Commit with "#${n}" in every message, then git push origin HEAD:refs/heads/fix/${n}. Set label status/in-progress on the issue at start; never set status/implemented or comment a final status (the merge step does).
If the issue needs an owner decision you cannot make: commit what is safe, add label status/blocked with a one-line comment, and say so in summary.${tell('Before you start, format "Doing: <what>"')}
${lean}`,
  { label: `impl #${n}`, phase: 'Implement', isolation: 'worktree', schema: IMPL })

const review = (n, round) => agent(
  `Independent review of branch ${br(n)} for issue #${n} (gh issue view ${n}). git fetch origin; diff: git diff origin/${base}...origin/${br(n)}.
Check: every "Done when" item met; the tests are good (not the order of commits) and a bug fix shows that its test fails without the fix; framework updated everywhere (skills, templates, Banking snippets, docs, sample); house rules (comments default none, blank-line grouping, if-statement on its own line, one constructor parameter per line); no workaround hiding a framework gap.
Approve only if nothing blocking remains. Findings: one line each, with file:line, blocking ones only.
A finding likely to recur (it is a pattern, not a one-off) and not yet in ${lessons}: append one line there under the right heading, with the issue number.
${lean}`,
  { label: `review #${n}${round ? ' (2)' : ''}`, phase: 'Review', schema: REVIEW })

const fix = (n, findings) => agent(
  `Fix the review findings on branch ${br(n)} (issue #${n}): git fetch origin && git checkout --detach origin/${br(n)}; when done git push origin HEAD:${br(n)}.
Findings:
${findings.map(f => '- ' + f).join('\n')}
Where a finding is a bug: add a test and show once that it fails without the fix. Commit with "#${n}". ${lean}`,
  { label: `fix #${n}`, phase: 'Fix', isolation: 'worktree', schema: IMPL })

const merge = (n, summary) => agent(
  `Merge origin/${br(n)} into ${base} (issue #${n}). Another workflow may merge into ${base} at the same time: work detached in this worktree, never switch to ${base}.
git fetch origin && git checkout --detach origin/${base} && git merge --no-ff origin/${br(n)} -m "Merge ${br(n)} (#${n})".
On conflict: resolve only if mechanical; else git merge --abort and report merged=false, conflict=true.
After the merge run (background, log, grep): ${mergeGates.join('; ')}. A mechanical failure (line limit, formatting, snippet sync, PublicAPI list): fix it, commit with "#${n}", re-run. Any other failure → merged=false.
Passing → git push origin HEAD:${base}. Push rejected (someone merged first) → git fetch, git merge origin/${base}, re-run those gates, push again (max 3 tries).
After a successful push, free disk: remove every other worktree under .claude/worktrees that is clean and whose HEAD is already in origin/${base} (git merge-base --is-ancestor HEAD origin/${base}), never your own or a locked one.
Then delete the merged branch: git push origin --delete ${br(n)} (also a superseded fix/${n} when you merged a -rebased one).
Then on the issue: comment (commits, what ran, what did not run; summary: ${JSON.stringify(summary)}), remove status/in-progress, add status/implemented.${tell('Only when merged and pushed, format "Done: <what>"')}
${lean}`,
  { label: `merge #${n}`, phase: 'Merge', isolation: 'worktree', schema: MERGE })

const rebase = n => agent(
  `Branch ${br(n)} (issue #${n}, gh issue view ${n}) conflicts with origin/${base}, which moved on. git fetch origin && git checkout --detach origin/${br(n)} && git rebase origin/${base}.
Resolve every conflict by keeping what ${base} now has and re-applying #${n}'s intent in that new style (e.g. code moved into lambdas: apply the change there). Run the affected gates; fix failures #${n} causes.
Never force-push: push to a NEW branch, git push origin HEAD:refs/heads/${br(n)}-rebased, and return that name as branch. ${lean}`,
  { label: `rebase #${n}`, phase: 'Fix', isolation: 'worktree', schema: IMPL }).then(r => {
    if (r && r.pushed) branches[n] = br(n) + '-rebased'
    return r
  })

const results = []

const landed = async (n, summary) => {
  let m = await merge(n, summary)
  if (m && !m.merged && m.conflict) {
    const r = await rebase(n)
    const v = r && r.pushed ? await review(n, 1) : null
    if (v && v.approve) m = await merge(n, summary)
  }

  return m
}

for (const n of rebaseFirst) {
  const r = await rebase(n)
  const v = r && r.pushed ? await review(n, 1) : null
  const m = v && v.approve ? await merge(n, r.summary) : null
  results.push({ n, ok: !!m, merged: !!(m && m.merged), mergeNote: m ? m.reason : (v ? v.findings.join('; ') : 'rebase failed') })
  if (!m || !m.merged) {
    log(`#${n} not merged after rebase; stopping`)
    return results
  }
}

for (const item of repair) {
  const n = item.n
  let findings = item.findings
  let fixed = null
  let v = null
  for (let round = 0; round < 2; round++) {
    fixed = await fix(n, findings)
    v = fixed && fixed.pushed ? await review(n, 1) : null
    if (!v || v.approve) break

    findings = v.findings
  }
  const m = v && v.approve ? await landed(n, fixed.summary) : null
  results.push({ n, ok: !!m, merged: !!(m && m.merged), mergeNote: m ? m.reason : (v ? v.findings.join('; ') : 'repair failed') })
  if (!m || !m.merged) {
    log(`#${n} not merged after repair; stopping`)
    return results
  }
}

for (const n of mergeOnly) {
  const m = await merge(n, 'implemented and reviewed in an earlier run')
  results.push({ n, ok: true, merged: !!(m && m.merged), mergeNote: m ? m.reason : 'merge agent failed' })
  if (!m || !m.merged) {
    log(`#${n} not merged: ${m ? m.reason : 'merge agent failed'}; stopping`)
    return results
  }
}

for (const [w, wave] of waves.entries()) {
  log(`Wave ${w + 1}/${waves.length}: ${wave.map(n => '#' + n).join(' ')}`)

  const done = await pipeline(
    wave,
    n => implement(n),
    async (impl, n) => {
      if (!impl || !impl.pushed) return { n, ok: false, why: impl ? impl.summary : 'implement failed' }

      let verdict = await review(n, 0)
      for (let round = 0; round < 2 && verdict && !verdict.approve; round++) {
        const fixed = await fix(n, verdict.findings)
        if (!fixed || !fixed.pushed) return { n, ok: false, why: 'fix failed' }

        verdict = await review(n, 1)
      }

      if (!verdict || !verdict.approve) return { n, ok: false, why: (verdict ? verdict.findings : ['review failed']).join('; ') }

      return { n, ok: true, summary: impl.summary, notRun: impl.notRun }
    },
  )

  for (const r of done.filter(Boolean)) {
    if (!r.ok) {
      log(`#${r.n} not merged: ${r.why}`)
      results.push(r)
      continue
    }

    const m = await landed(r.n, r.summary)
    results.push({ ...r, merged: !!(m && m.merged), mergeNote: m ? m.reason : 'merge agent failed' })
  }

  const blocked = results.filter(r => wave.includes(r.n) && !r.merged)
  if (blocked.length) {
    if (progress) await agent(
      `${tell('One line per item, format "Stuck: <what, why>"')} Items: ${blocked.map(r => `#${r.n}: ${r.why || r.mergeNote}`).join(' | ')}. gh issue view <n> gives the title. Do nothing else.`,
      { label: 'report stuck', phase: 'Merge' })
    log(`Stopping after wave ${w + 1}: ${blocked.map(r => '#' + r.n).join(' ')} not merged; later waves depend on it`)
    break
  }
}

return results
