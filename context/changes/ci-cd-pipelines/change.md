---
change_id: ci-cd-pipelines
title: Feature branch validation and automated releases
status: implementing
created: 2026-12-03
updated: 2026-12-03
archived_at: null
---

## Notes

Establish a CI/CD workflow in which feature work and all related commits are made on feature branches. When the work is complete, open a pull request to main and run build and unit test validation on the pull request. Eventually, run UI tests there as well once they work on GitHub; for now, assume they only work locally. Automatically create a new release after the pull request is merged into main.


The supported workflow excludes direct or force pushes that move main back to a previously merged commit. The user accepted this assumption on 2026-12-03; branch protection is addressed in phase 2.
