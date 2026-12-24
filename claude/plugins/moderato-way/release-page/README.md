# Release page
One private claude.ai page for all releases; `index.html` is generic and does not change per release. A release = one JSON file + its screenshots.

|Served path|What|
|-|-|
|`index.html`|This folder's `index.html`|
|`releases/index.json`|`["0.1.0-preview.4", ...]`, newest first|
|`releases/<version>/release.json`|The release|
|`releases/<version>/<shot>.jpg`|Screenshots named in it|

```json
{
  "version": "0.1.0-preview.4",
  "date": "2026-12-24",
  "theme": "Review feedback",
  "status": "released",
  "summary": ["Two or three short lines"],
  "changes": [
    { "title": "Outcome for a user", "group": "New | Better | Fixed | Breaking", "detail": "Optional, shown on click", "tested": "What the tester did and saw", "issues": [388], "shots": [{ "src": "388-error.jpg", "alt": "What it shows" }] }
  ],
  "gates": [{ "name": "Build", "ok": true, "note": "0 warnings" }],
  "toTry": ["What the owner still wants to try"],
  "open": ["Known problems, not tested, not run"]
}
```

Add a release: write its JSON, read the served `releases/index.json`, put the version in front, publish those files with `publish_files` to the slug in `.claude/way.json` (`releasePage`). Other files stay served.
