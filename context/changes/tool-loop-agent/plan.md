# Tool loop agent for code review Implementation Plan

## Overview

Replace direct generation in packages/code-reviewer with a reusable AI SDK 6 reviewer. Future evaluation callers can use the same agent configuration as production without copying policy or parsing text.

## Current State Analysis

The package combines schema, prompt, default Codex model and generation in src/index.ts. Its Node tests import built ESM and inject MockLanguageModelV3. The package is currently untracked; preserve local files and exclude generated output from delivery.

## Desired End State

Existing consumers keep reviewDiff, Review and reviewSchema. New consumers import reviewer or createReviewer(model) and read the typed output from agent.generate({ prompt: diff }). Direct SDK calls accept SDK inputs; use reviewDiff for the nonblank guard.

### Key Discoveries:

- src/index.ts:5 defines the schema; :16 accepts model injection; :26 separates system policy from the untrusted diff.
- review.test.mjs:18 covers empty results, :23 malformed output and :29 blank input.
- tsconfig.json:5 uses NodeNext; use .js relative specifiers and preserve declaration emission.
- node_modules/ai/docs/03-agents/02-building-agents.mdx:173 shows structured output; node_modules/ai/src/agent/tool-loop-agent.ts:112 maps instructions to system.
- node_modules/ai-sdk-provider-codex-cli/dist/index.js:301 flags SDK tools as unsupported; :1485 forwards JSON schema to Codex.

## What We're NOT Doing

No Promptfoo installation, adapter, datasets or eval configuration. No SDK 7 migration, new dependencies, CLI runs, repository tools, prompt tuning, schema changes or desktop changes.

## Implementation Approach

All paths and commands below are relative to packages/code-reviewer. Keep imports one-way: entry point → agent → schema, prompt and model modules. Never import the entry point from a leaf. The ready instance captures configuration at import; the wrapper preserves call-time defaults. Keeping the instruction against tools is not a technical restriction on Codex-native tools.

## Phase 1: Extract review modules

### Overview

Freeze existing behavior before changing generation.

### Changes Required:

#### 1. Schema

**File**: src/schemas/review.ts

**Intent**: Give output validation one owner.

**Contract**: Define findingSchema and compose reviewSchema with findings as an array, including empty. Preserve file/message strings, positive integer line, low/medium/high severity and inferred Review.

#### 2. Instructions and model

**File**: src/prompts/review.ts, src/model.ts, src/providers/codex.ts

**Intent**: Separate trusted policy and provider configuration.

**Contract**: Move the system string verbatim into reviewInstructions. Keep the diff separate. createReviewModel() selects CODEX_MODEL || "gpt-6-sol" on each call. The dedicated Codex provider retains the read-only sandbox, never approvals, forced ChatGPT login and both API key overrides set to empty strings.

#### 3. Compatibility and tests

**File**: src/index.ts, review.test.mjs

**Intent**: Characterize the public contract while still using generateText.

**Contract**: Re-export reviewSchema and type Review. Keep reviewDiff(diff: string, model?: LanguageModel): Promise<Review>. Add offline fixtures and inspect recorded model calls as described below.

### Success Criteria:

#### Automated Verification:

- Run `npm run typecheck` against extracted modules.
- Run `npm test` with existing and new contract cases passing.

#### Manual Verification:

- Compare extracted instructions and Codex settings with the original; no policy or default changes.

**Implementation Note**: Review the offline evidence with the author before starting phase 2.

## Phase 2: Expose the reusable agent

### Overview

Switch the single generation path to AI SDK 6.

### Changes Required:

#### 1. Agent

**File**: src/agent.ts

**Intent**: Provide a ready reviewer and isolated instances for injected models.

**Contract**: Export createReviewer(model: LanguageModel) returning a ToolLoopAgent with model, instructions: reviewInstructions and output: Output.object({ schema: reviewSchema }). Export reviewer built with the default model. No SDK tools or custom loop. Import must not launch Codex or require login.

#### 2. Entry point

**File**: src/index.ts

**Intent**: Keep existing callers independent of SDK result metadata.

**Contract**: Re-export reviewer and createReviewer alongside prior exports. Reject blank input before generation. Delegate to createReviewer with the supplied model or a fresh default model to preserve per-call environment lookup. Pass the original diff as prompt to generate and return only output. Do not mask errors.

#### 3. Consumer checks

**File**: review.test.mjs

**Intent**: Verify compiled ESM without invoking the default provider.

**Contract**: Import the public exports from ./dist/index.js. Inspect reviewer.generate without calling it. Exercise the same factory-created agent twice with distinct prompts and mock responses; verify independent calls and parity with reviewDiff.

### Success Criteria:

#### Automated Verification:

- Run `npm run typecheck` after migrating to ToolLoopAgent.
- Run `npm test` offline including compiled imports, isolated repeated calls and wrapper parity.

#### Manual Verification:

- Inspect dist/index.d.ts and re-exports for typed Review output and confirm no evaluation setup or dependency changes.

**Implementation Note**: Review the offline evidence with the author before closing the change.

## Testing Strategy

### Unit Tests:

Use node:test and MockLanguageModelV3. Accept empty findings and a complete finding on line 1. Reject missing fields, line 0, fractional lines and unknown severity with AI_NoObjectGeneratedError through reviewDiff. Whitespace-only input must produce the existing non-empty error with zero model calls. Check a provider error is not turned into empty findings.

### Integration Tests:

Exercise built ESM only. Record a synthetic diff containing instruction-like text and surrounding whitespace. Assert unchanged user content, separate trusted instructions, no SDK tools and one generation per successful input. Check the second call contains no previous diff. This tests message construction, not model compliance.

### Manual Testing Steps:

1. Compare the extracted policy and provider options against the original source.
2. Follow the generated declaration exports to verify typed findings for both interfaces. Review the package diff for scope. No live model required.

## Performance Considerations

No extra model round trips or conversation history. Do not add a manual loop or change SDK retry behavior.

## Migration Notes

No consumer or data migration. To roll back phase 2, restore phase 1 generation and remove only the new agent exports and tests together. Preserve the baseline package independently of generated dist files.

## References

- [Change](./change.md) and [original entry point](../../../packages/code-reviewer/src/index.ts)
- [Offline tests](../../../packages/code-reviewer/review.test.mjs) and [AI SDK skill](../../../packages/code-reviewer/.agents/skills/ai-sdk/SKILL.md)

## Progress

> Append the commit SHA when a step lands. Keep titles stable.

### Phase 1: Extract review modules

#### Automated

- [x] 1.1 Run `npm run typecheck` against extracted modules. — 9f8285c
- [x] 1.2 Run `npm test` with existing and new contract cases passing. — 9f8285c

#### Manual

- [x] 1.3 Compare extracted instructions and Codex settings with the original; no policy or default changes. — 9f8285c

### Phase 2: Expose the reusable agent

#### Automated

- [x] 2.1 Run `npm run typecheck` after migrating to ToolLoopAgent. — 55b04a1
- [x] 2.2 Run `npm test` offline including compiled imports, isolated repeated calls and wrapper parity. — 55b04a1

#### Manual

- [x] 2.3 Inspect dist/index.d.ts and re-exports for typed Review output and confirm no evaluation setup or dependency changes. — 55b04a1
