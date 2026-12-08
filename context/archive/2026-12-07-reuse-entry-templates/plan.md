# Reuse entry templates Implementation Plan

## Overview

Implement FR-004: named reusable templates containing Jira ID, title, optional work description and duration, with management and selection when adding an entry. Saved entries are snapshots independent of subsequent template edits or deletion.

## Current State Analysis

The entry dialog and save path are in `src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor`; `WorkdayService` validates and saves entries and enforces day behavior. SQLite initialization in `src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs` supports versions 2–4 and initializes new databases at version 4. `JiraWorkItemsPage.razor` provides an existing management view; navigation and dependency registration are in `Components/Layout/NavMenu.razor` and `MauiProgram.cs`. UI must use `src/TimesheetAssistant/UI-PLAYBOOK.md` and English text.

## Desired End State

Users manage locally persisted templates from navigation and select one from a wrapping list of named badges near the top of Add entry for a chosen day. Clicking a badge immediately fills the editable fields; saving proceeds normally. Template operations never alter saved entries or Jira work items. Verify upgrade, restart, validation and the real desktop workflow.

### Key Discoveries

- `WorkdayPage.razor:116` owns the entry dialog; `:570` saves through the existing service.
- `WorkdayService.cs:158` routes adds through validation and the existing store.
- `SqliteWorkEntryStore.cs:26` inspects and migrates existing databases; `:120` creates new storage.
- `JiraWorkItemsPage.razor` and `NavMenu.razor:10` supply management and navigation patterns.

## What We're NOT Doing

- Automatic entry save upon selection, changing existing entries, Jira network integration, synchronization, or a full UI suite without explicit user request.
- A separate IntegrationTests project, a new hosted CI gate, or changes to archived documentation.

## Implementation Approach

Follow the user-selected sequence: management UI first, then connect validated durable CRUD, then integrate selection into the existing Add entry dialog. Phase 1 must not claim data is saved: show a clear unavailable state until phase 2 connects real storage. Store copied Jira fields rather than a foreign key to the Jira item. Use existing workday entry saving for validation, out-of-office rules and transfer confirmation reset.

## Phase 1: Management UI

### Overview

Create the management surface and navigation without presenting temporary data as durable.

### Changes Required:

#### 1. Templates view and navigation

**Files**: `src/TimesheetAssistant/Features/EntryTemplates/`, `src/TimesheetAssistant/Components/Layout/NavMenu.razor`

**Intent**: Provide a Templates page, empty state, list and create/edit/delete interaction using the existing management view and UI playbook. Until phase 2, disable persistence-dependent actions and clearly state that template management is unavailable; do not introduce mock saved data.

**Contract**: Route `/templates`; template fields are name, Jira ID, title, optional description and duration. Provide accessible labels, validation/error placement, cancellation and deletion confirmation consistent with existing patterns.

### Success Criteria:

#### Automated Verification:

- Solution builds: `dotnet build TimesheetAssistant.sln`.

#### Manual Verification:

- Templates navigation and unavailable state render without claiming that template changes are saved.

## Phase 2: Logic and storage

### Overview

Connect the page to validated, locally persisted template CRUD and migrate supported databases safely.

### Changes Required:

#### 1. Template model and service

**Files**: `src/TimesheetAssistant.Core/Features/EntryTemplates/`, `src/TimesheetAssistant.UnitTests/Features/EntryTemplates/`

**Intent**: Implement feature-owned template operations and validation using existing duration and entry conventions; return actionable failures for invalid input, duplicate names, missing records and storage errors.

**Contract**: Require a trimmed nonempty name unique ignoring case; require Jira ID and title, allow empty description, and use the same duration constraints as entries. Define one consistent case-insensitive comparison for service and persistence, including non-ASCII names. Each template stores independent Jira ID and title values.

#### 2. Persistence and composition

**Files**: `src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs`, `src/TimesheetAssistant/Features/EntryTemplates/`, `src/TimesheetAssistant/MauiProgram.cs`

**Intent**: Add durable template storage and connect the page to the service, preserving existing initialization safety and error handling.

**Contract**: Add an atomic schema upgrade from each currently supported version 2, 3 and 4 to a new version, and create the equivalent schema for new databases. Preserve all prior data and validate the new schema at startup; unsupported or damaged databases must not be replaced. Store snapshots without a foreign key to Jira items or entries; enforce name uniqueness consistently at the storage boundary.

#### 3. Desktop verification

**Files**: `src/TimesheetAssistant.UiTests/Features/EntryTemplates/`, `context/changes/reuse-entry-templates/verification.md`

**Intent**: Cover durable template management and upgrade behavior through the real application on isolated data, recording execution evidence.

**Contract**: Test create/edit/delete, duplicate name rejection, restart persistence, and upgrade of supported existing data including entries and confirmations; retain diagnostics and report executed test counts.

### Success Criteria:

#### Automated Verification:

- Unit tests pass: `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj`.
- Targeted desktop tests pass against a published Release executable, including CRUD, restart and supported-version migration with preserved data.

#### Manual Verification:

- Author confirms template management and error messages in the real application.

## Phase 3: Use in entry form

### Overview

Let the user apply a saved template while adding an entry for an already selected day.

### Changes Required:

#### 1. Template selection in Add entry

**Files**: `src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor`, `src/TimesheetAssistant/Features/Workdays/EntryDraft.cs`

**Intent**: Show a template selection section near the top of Add entry as a tag-like list of clickable badges, each displaying its template name. Arrange badges side by side and wrap them naturally to multiple lines; do not use a dropdown. Reuse existing error, loading and empty-state conventions.

**Contract**: Clicking a badge immediately replaces Jira ID, title, description and duration, leaving the selected date unchanged. Badges are keyboard-operable controls with accessible names and visible focus. Selecting a template does not mutate it; cancellation writes nothing. Save creates an independent entry through `WorkdayService`, retaining existing validation, out-of-office and confirmation-reset rules. No selector is required when editing an existing entry.

#### 2. Behavior verification

**Files**: `src/TimesheetAssistant.UiTests/Features/EntryTemplates/`, `context/changes/reuse-entry-templates/verification.md`

**Intent**: Verify the end-to-end entry flow and its interaction with existing day rules on isolated storage.

**Contract**: Cover named badge selection, keyboard activation, chosen date retention, replacement of populated fields, cancellation, editable draft, save and restart, later template edit/delete without changing the saved entry, and transfer confirmation reset after adding to a confirmed day. Cover unavailable storage and out-of-office constraints using existing patterns.

### Success Criteria:

#### Automated Verification:

- Unit tests pass: `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj`.
- Targeted desktop template-entry scenarios and smoke group pass against a published Release executable; `Category=Smoke` executes at least one test.

#### Manual Verification:

- Author confirms named badges wrap across lines, selection and editing work on a chosen day, and the saved entry remains unchanged after template changes.

## Testing Strategy

### Unit Tests

Cover required values, duration boundaries, duplicate name normalization including non-ASCII, CRUD outcomes and storage failures with fakes; no real storage in UnitTests.

### Desktop UI Tests

Use the real published Windows application and scenario-owned isolated storage for migration, CRUD, restart and entry workflows. Run targeted tests and smoke, not the full suite unless explicitly requested. Record commands, counts, result and diagnostics in verification.md.

### Manual Testing Steps

1. Review the phase 1 unavailable state.
2. Create and edit templates, restart, delete one, and review duplicate/error feedback.
3. Apply a template to a chosen day, edit and save, then change/delete the template and inspect the saved entry.

## Performance Considerations

Expected local, single-user usage needs no new performance infrastructure; keep selection responsive with a modest local list.

## Migration Notes

Additive migration must handle versions 2, 3 and 4 and retain existing version-specific safety checks. Verify new and upgraded databases, failure behavior and restart. Do not silently recreate a database on failure.

## References

- `context/foundation/prd.md` — FR-004 and FR-005.
- `context/foundation/roadmap.md` — S-06 and local verification rules.
- `src/TimesheetAssistant/Features/Workdays/SqliteWorkEntryStore.cs:26` — schema inspection and migration.
- `src/TimesheetAssistant/Features/Workdays/WorkdayPage.razor:116` — entry dialog.
- `src/TimesheetAssistant/UI-PLAYBOOK.md` — UI conventions.
- `src/TimesheetAssistant.UiTests/README.md` — publish and test commands.

## Progress

> Convention: `- [ ]` pending, `- [x]` done. Append ` — <commit sha>` when a step lands.

### Phase 1: Management UI

#### Automated

- [x] 1.1 Solution builds: `dotnet build TimesheetAssistant.sln`. — c46ba1a

#### Manual

- [x] 1.2 Templates navigation and unavailable state render without claiming that template changes are saved. — c46ba1a

### Phase 2: Logic and storage

#### Automated

- [x] 2.1 Unit tests pass: `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj` (Release, 139 passed).
- [x] 2.2 Targeted desktop tests pass against a published Release executable, including CRUD, restart and migrations from schema versions 2, 3 and 4 (4 passed; see `verification.md`).

#### Manual

- [x] 2.3 Author confirms template management and error messages in the real application.

### Phase 3: Use in entry form

#### Automated

- [x] 3.1 Unit tests pass: `dotnet test src/TimesheetAssistant.UnitTests/TimesheetAssistant.UnitTests.csproj` (Release, 146 passed).
- [x] 3.2 Targeted desktop template-entry scenarios and smoke group pass against a published Release executable; `Category=Smoke` executes at least one test (4 targeted + 1 smoke passed; see `verification.md`).

#### Manual

- [x] 3.3 Author confirms named badges wrap across lines, selection and editing work on a chosen day, and the saved entry remains unchanged after template changes.
