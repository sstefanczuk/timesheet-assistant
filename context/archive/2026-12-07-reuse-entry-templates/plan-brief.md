# Reuse entry templates — Plan Brief

> Full plan: [plan.md](plan.md)

## What & Why

Provide reusable named templates for recurring work so the user can fill an entry without repeatedly typing its details. Existing saved entries remain independent of templates.

## Starting Point

The application already has a work entry form, local SQLite storage with schema upgrades, and a separate Jira work item management page. Templates do not yet exist.

## Desired End State

The user manages templates on a Templates page and selects one from named, clickable badges near the top of Add entry for a chosen day. Badges wrap onto additional lines as needed. Clicking one immediately fills the entry fields while retaining the date; saving follows the existing entry rules.

## Key Decisions Made

| Decision | Choice | Why |
| --- | --- | --- |
| Management | Separate Templates page in navigation | Keeps management separate from entry recording. |
| Selection | Wrapping, tag-like badges near the top of Add entry; no dropdown | Makes templates directly visible and selectable within the chosen day workflow. |
| Name | Required, case-insensitively unique | Makes selection distinguishable. |
| Existing form data | Immediately replaced by template fields | User chose the direct interaction. |
| Jira item | Copy ID and title into template | Later item changes or deletion do not alter templates. |
| Phases | UI first, persistence second, entry integration third | User requested this order; verification is ongoing. |

## Scope

**In scope:** Template CRUD, local persistence, selection in Add entry, validation, migration and targeted verification.

**Out of scope:** Jira integration, automatic entry saving, template synchronization and retroactive changes to entries.

## Architecture / Approach

Build the management view using existing UI conventions, initially with clearly non-persistent controls. Add a feature-owned model, service and SQLite storage with an additive migration, then use template snapshots to populate the existing entry form and save through the existing workday service.

## Phases at a Glance

| Phase | What it delivers | Key risk |
| --- | --- | --- |
| 1. Management UI | Navigation and management view | UI must not imply persistence before it exists. |
| 2. Logic and storage | Validated CRUD and migration | Existing databases and entries must survive upgrade. |
| 3. Use in entry form | Select and apply a template to a new entry | Preserve date and existing day rules. |

**Prerequisites:** S-01 complete; Windows .NET 10 and MAUI workload for implementation verification.
**Estimated effort:** Not estimated; phase outcomes and checks define progress.

## Open Risks & Assumptions

- Schema upgrades must preserve work entries, day types and transfer confirmations, including older supported database versions.
- Local real-desktop verification is required; the hosted desktop CI gate remains deferred.

## Success Criteria (Summary)

- Templates can be created, edited and deleted and survive restart.
- Clicking a named badge fills a new entry without changing its date; badges wrap to additional lines, and subsequent template changes cannot change saved entries.
- Existing validation, transfer reset and storage behavior remain intact.
