# moderato-way (temporary)
Way of working until the factory and the analysis tool take over (#400). State lives in GitHub issues; this plugin holds the process.

|Skill|Use|
|-|-|
|`review-feedback`|Turn the owner's feedback into High issues covering the whole code base|
|`triage`|Give loose issues a type, priority and release|
|`decide`|Settle a `type:decision` issue with the owner, write the ADR|
|`deliver`|Refine a release with the owner, then run `workflows/deliver.js` in the background: build, review, test in the running app, publish|

`release-page/` is the generic page that shows every release with its screenshots.
`workflows/fix-issues.js` does implement → review → fix → merge per issue; `deliver.js` calls it and then releases.

Per repository: `.claude/way.json`.

|Key|Meaning|
|-|-|
|`lessons`|File with recurring review findings, read before every push|
|`mergeGates`|Commands run after each issue merge|
|`releaseGates`|Commands and workflow dispatches that must pass before the pull request to `main`|
|`release`|How to publish and probe; `null` = merge to `main` only|
|`runApp`|How the tester starts the real app|
|`releasePage`|Slug of the release page|
