---
name: review-feedback
description: Turn the owner's review feedback on code or behaviour into prioritised issues that cover the whole code base. Use after any review round or remark about quality.
---

# Review feedback → issues
- One issue per rule or bug, priority High (Urgent when broken now), in the current release, `status/ready`.
- Never narrow the remark: "Done when" names every place it applies (packages, templates, generators, test example, sample, skills, checklists).
- "Done when" includes a guard (analyzer, lint rule or test) and a line in the lessons file.
- Count the existing hits first and put the number in the issue.
- A choice the owner has to make: ask now, or `type/decision` + `status/blocked`.
- Only file issues. Building waits for `deliver`.
