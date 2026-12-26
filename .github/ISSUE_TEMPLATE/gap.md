---
name: Gap
about: Something an app (or the Ticketing harness) had to guess or work around because the framework, a template or a skill fell short.
title: "fix(<area>): "
labels: ["type:bug"]
---

## What happened
<!-- Where the agent or developer had to guess, and the workaround used. -->

## Expected
<!-- What the framework, template or skill should provide. -->

## Where
<!-- App/sample, file, skill reference. -->

## Structured input (automated sources, optional)
<!-- Instead of free text, one json block (shape: framework-feedback skill). Evidence short, no client data. kind: pick one of failed-gate, retries, skill-over-token-budget, guessed-convention. -->
```json
{
  "kind": "failed-gate",
  "skill": { "name": "", "version": "" },
  "evidence": "",
  "context": { "gate": "", "stack": "", "runId": "" }
}
```
