---
change_id: docs-only-ci-optimization
title: Avoid unnecessary builds and releases for documentation changes
status: implementing
created: 2026-12-03
updated: 2026-12-04
archived_at: null
---

## Notes

Avoid full application builds and new releases for changes limited to documentation. Keep a lightweight required pull request check for documentation-only changes, while changes to application code or build configuration continue through the full build, unit tests and release workflow. Ensure the required check does not remain pending when expensive jobs are skipped.


