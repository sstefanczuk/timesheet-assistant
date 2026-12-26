# Tool loop agent for code review — Plan Brief

> Full plan: [plan.md](./plan.md)

## What & Why

Make the reviewer reusable without copying its prompt or validation into a future evaluation harness.
Keep the existing function for consumers who only want findings.

## Starting Point

One TypeScript file owns the Codex defaults, system instructions, Zod schema and generateText call.
Three offline tests exercise the compiled function with a mock model.

## Desired End State

Import reviewer for direct SDK use or createReviewer(model) for a chosen model.
Read the structured output from generate; use reviewDiff for blank-input validation and a plain Review.

## Key Decisions Made

| Decision | Choice | Why |
| --- | --- | --- |
| Context | Supplied diff only, no SDK tools | Preserve current policy and provider compatibility. |
| Public API | Instance and factory alongside existing exports | Support direct reuse and isolated model substitution. |
| SDK | Stay on AI SDK 6 | Installed 6.0.353 supports structured agent output. |
| Verification | Offline only | No login, network generation or model costs. |

## Scope

**In scope:**

- Extract Zod schemas, trusted prompt and model defaults.
- Replace direct generation with ToolLoopAgent.
- Test compiled imports, input isolation and validation.

**Out of scope:**

- Promptfoo setup, adapters, datasets and evaluations.
- SDK upgrades, new tools, prompt changes and live CLI tests.

## Architecture / Approach

The entry point re-exports the agent, factory, schema and type.
The agent combines instructions and structured output with the chosen model.
The ready instance reads defaults at import; reviewDiff reads them per call unless a model is supplied.
Both use the same factory, not separate generation implementations.

## Phases at a Glance

| Phase | What it delivers | Key risk |
| --- | --- | --- |
| 1. Extract review modules | Separate modules and contract tests | Accidental policy or schema drift |
| 2. Expose the reusable agent | Public exports and wrapper migration | Import side effects or cross-call state |

**Prerequisites:** Local code-reviewer package, Node.js, npm and installed locked dependencies.
**Estimated effort:** One short implementation session plus offline review.

## Open Risks & Assumptions

- Mock calls verify message boundaries, not model behavior or live CLI authentication.
- No SDK tools does not disable native Codex capabilities.
- The package is untracked; preserve its source and tests when delivering the change.

## Success Criteria (Summary)

- Type checking and npm tests pass in both phases.
- Existing callers retain the same validation, result shape and errors.
- The compiled agent can be imported and reused with independent mock inputs.
