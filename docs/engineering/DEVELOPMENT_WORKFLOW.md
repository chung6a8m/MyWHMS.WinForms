# Development workflow

This repository is the independent `net48` Windows client for MyWHMS. Read [Owner decisions](../decisions/OWNER_DECISIONS.md), [architecture](../architecture/CLIENT_ARCHITECTURE.md), [roadmap](../roadmap/ROADMAP.md), the relevant UI/domain/integration contract and [acceptance](../acceptance/ACCEPTANCE.md) before changing product behavior.

## Current boundary

The Owner explicitly requested the initial design dossier and a repository commit. The empty-repository bootstrap may therefore be committed to `main`. It contains design and repository guidance, not an implemented application or accepted runtime gate. This specific authorization is not a standing authorization to merge future implementation PRs or publish releases.

Each implementation increment normally uses an independent branch/PR. No automatic merge, deployment, installer rollout or release publication follows merely from passing checks; use the authorization actually supplied for that work. Routine reversible edits, investigation and required verification within the authorized increment do not need repeated permission questions.

## Increment loop

1. **Establish the candidate.** Read the current default branch and applicable instructions. Preserve user changes. Record the backend contract revision and the client base SHA. Do not apply source examples from an unverified Krypton version as if they matched the package pin.
2. **Bound the deliverable.** Select one roadmap increment or a clearly named subincrement. Identify the screens/actions, interface changes, acceptance IDs and explicit non-goals. Reuse existing patterns instead of starting a second UI framework.
3. **Prepare the impact plan.** Follow [testing policy](TESTING_CI_POLICY.md). Include the full delta from every reused evidence revision and shared dependency/toolchain effects.
4. **Implement the smallest complete behavior.** Keep UI/binding, application state, HTTP and infrastructure responsibilities distinct. Add meaningful behavior tests and targeted regression coverage. A new invariant should be demonstrated by a relevant failure/negative case where practical; do not add ceremonial tests for harmless text edits.
5. **Verify the candidate.** Run affected checks on the declared inputs. Use Windows for `net48`/Krypton runtime evidence. Review the diff and the resulting behavior, not just test counts. Fix findings before presenting readiness.
6. **Prepare a reviewable PR.** Explain the concrete user problem, resulting behavior, source mapping, scope, actual verification and remaining limits. Separate implemented behavior from design proposals and inherited receipts.
7. **Close out only the qualified scope.** Record applicable results and authorization. After an authorized merge, identify the merge/main SHA and any separate main CI. Preserve original tested SHAs.

The purchase flow is the first business slice. A module not yet implemented remains visibly planned in the coverage map; do not mark full client parity because the first slice works.

## Branches and commits

Use readable branch names such as `feat/wf-02-session-client` or `fix/wf-04a-line-identity`. Make focused commits with a concrete purpose. Stage explicit paths and inspect the staged diff. Never include credentials, binary output, package caches, runtime logs, local settings, test databases or editor drafts.

Follow `.editorconfig` and `.gitattributes`; do not mechanically rewrite unrelated files for encoding. Update docs with the behavior they describe. Vendor source is a reference unless a later explicit patch decision changes that policy; package replacement or a new vendor fork is not a routine UI implementation choice.

## UI change checklist

- Use the [control policy](../ui/UI_CONTROL_POLICY.md) and the qualified sample closest to the screen.
- Keep the shared theme/font/DPI/layout convention; justify native/custom exceptions.
- Wire command availability, busy state, error state and focus consistently.
- Keep master/detail editing isolated from saved list data and each document tab isolated from other tabs.
- Honor Save / Discard / Cancel for unsent edits and the stricter unresolved-command rule in [recovery](RECOVERY_CONTRACT.md).
- Dispose tab scopes/subscriptions and reject late responses for obsolete document/account generations.
- Do not persist unsaved business payloads in layout, logs, updater files or a newly introduced local database.

These are behavioral review points. They do not require rerunning every visual case for an unrelated change; the impact plan chooses applicable evidence.

## Backend contract changes

The client consumes the inspected native API contract. If an authorized lookup, report, export or other operation lacks a suitable non-script contract, document the exact gap and its smallest backend extension. Do not parse/evaluate web-generated scripts, widen permissions, copy server business rules into the client or connect to business SQL to bypass the gap.

A backend extension is tracked in the backend repository with its own source SHA, tests and authorization scope. Client evidence records the compatible pairing. Do not claim an endpoint exists simply because the web UI can perform a similar action.

## Review and evidence handoff

A review should be able to answer:

- Which Owner requirements and acceptance cases are affected?
- What can the user now do, and what remains planned?
- Which revision actually ran each check, against which backend and package/toolchain inputs?
- Which results were reused, why are they unaffected, and what was their original tested SHA?
- Which checks were unavailable, failed or remain unverified?
- Is the proposed merge/release action already authorized?

Source review, local checks, CI and Owner acceptance remain separate. Required CI failures or an unavailable required gate are not converted into a PASS by a narrative. Report a concrete blocker and the completed safe scope rather than silently weakening the gate.

## Scripts and commands

WF-00 supplies the solution and build/test/CI entry points described in the [toolchain record](WF-00-TOOLCHAIN.md). Later plan documents may name future interfaces; until those files exist, their commands remain planned instructions rather than completed verification. Once implemented, scripts must return meaningful exit codes and record their effective inputs. A script which discovered no tests or skipped all assertions cannot issue a successful runtime receipt.

## Resource discipline

Keep the frequent development loop small and application-focused. Coordinate heavy builds/test hosts across agents. Reuse output only for matching effective inputs; preserve provenance. Use disposable authorized fixtures and bounded logs. Retire only known task-owned artifacts after checking references; never delete user trial data or evidence to make a clean-looking workspace.
