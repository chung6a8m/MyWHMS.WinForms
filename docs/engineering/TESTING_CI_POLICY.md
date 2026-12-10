# Testing and CI policy

Status: policy used by the WF-00 implementation. Actual checks and source identities are recorded in [WF-00 evidence](../acceptance/evidence/WF-00.md); this policy itself does not assert a passing run. Read [acceptance](../acceptance/ACCEPTANCE.md), [Owner decisions](../decisions/OWNER_DECISIONS.md) and [development workflow](DEVELOPMENT_WORKFLOW.md).

## Purpose and evidence boundaries

Test the behaviors the change can affect, using enough evidence to bound the remaining risk. Prefer fast ViewModel/validation/DTO tests and focused Windows checks. The application targets `net48`; successful portable tests on another runtime or OS are useful for their declared assertions but do not prove Windows Framework execution, Designer, Krypton rendering or user interaction.

| Evidence label | What it establishes |
| --- | --- |
| SOURCE_REVIEWED | Documents, source or package metadata were inspected; no runtime assertion follows. |
| LOCAL_VERIFIED | Named checks actually ran in the recorded local environment on their stated tested SHA. |
| PR_CI_VERIFIED | Named PR CI checks completed on the recorded workflow run/attempt and tested revision. |
| MAIN_CI_VERIFIED | Named post-merge/default-branch checks completed on the distinct recorded main revision. |
| OWNER_ACCEPTED | The Owner explicitly accepted the stated increment/candidate and its declared limits. |

Use these as independent fields, not a ladder that automatically grants the other labels. Do not say PROTECTED CI VERIFIED without observing the applicable protection/required-check context. If CI is absent, unavailable or not run, record NOT_VERIFIED; a local run is not a substitute labeled as CI.

Individual results use PASS, FAIL, BLOCKED, NOT_VERIFIED or justified NOT_APPLICABLE. A report must make missing platform coverage visible. Runtime-dependent acceptance remains NOT_VERIFIED for a documentation-only change.

## Impact plan before execution

For each candidate, record:

1. Candidate SHA or working-tree identity, base SHA and intended increment/case scope.
2. Changed product paths and any shared effect from toolchain, package resolution, generated code, resource files, bindings, installer/update code, test fixtures or runners.
3. Affected assertions that must execute on the candidate, including regression for concrete defects.
4. Unaffected assertions proposed for reuse, the original receipt/tested SHA and the **full delta** from that SHA to the candidate, not only the last commit.
5. Required CI gates, exact environment/toolchain and any interactive-Windows checks.
6. Explicit gaps and why the bounded scope is enough; expand when the effect cannot be bounded.

Reused evidence retains its original tested SHA. A composite receipt can combine candidate executions and justified unaffected earlier results, but it must never relabel inherited results as new candidate executions. Changes to dependencies, compiler, generated output, test harness or shared UI bases can invalidate a large scope even when the edited diff is small.

## Practical check selection

| Change | Normal verification scope |
| --- | --- |
| Documentation only | Links, identifiers, pins and consistency with Owner decisions/source provenance; configured documentation CI if applicable. No invented runtime PASS. |
| ViewModel, validation, DTO conversion | Focused behavior tests on supported runtime; affected API contract assertions when wire behavior changes. |
| HTTP/session/error mapping | Focused adapter tests plus real HTTP against the declared disposable backend, including same-account recovery and relevant authorization outcomes. |
| Grid lookup, keyboard, binding, dirty state | Focused model tests plus actual Windows editor/keyboard/focus evidence for the affected patterns. |
| Shared theme/font/layout/DPI/control package | Broaden representative Windows visual/Designer checks across affected control families, states and recorded DPI settings. |
| Toolchain/package/resource changes | Locked restore/build, runtime assembly/resource load, runner and affected package/Designer/UI cases; do not reuse an incompatible dependency baseline. |
| Packaging/Onova | Run from packaged output; cover the changed update lifecycle, trust/integrity, failure and recovery paths. |
| Backend changes made in a separate authorized increment | Requalify affected client contracts against the new backend SHA and the backend's own applicable checks; preserve each repository's identities. |

Do not automatically replay the backend's entire historical business suite for a bounded client-only change. Existing backend scenarios can guide the client tests, but old backend receipts cannot prove the new adapter or UI. Fixtures and the expected results must be independent enough to detect a wrongly bound line, rounded amount or wrong account.

## Windows and UI qualification

Record Windows edition/build, architecture, .NET Framework runtime, Visual Studio/MSBuild/compiler, DPI/monitor arrangement, package lock identity, themes and input methods actually observed. The baseline targets Windows 10/11 x64; a run on one build does not silently qualify all versions.

Automated UI checks require an environment able to exercise the actual desktop controls. A service-only process, screenshot of a mockup or a headless source build is not keyboard/focus/Designer evidence. Use screenshots/video selectively to explain important states; retain machine-readable assertions and steps where possible. Mark mixed-monitor or unavailable hardware scenarios NOT_VERIFIED rather than fabricating a pass.

Choose the exact xunit.v3 package family, adapter and runner mode in WF-00, and document the real invocation. Do not assume that examples for a different package major or modern .NET run unchanged under `net48`. Test discovery failure or a zero-test run is not success. A runner qualification can use a controlled failing fixture to prove failures propagate; production regression tests should assert real behavior rather than duplicate implementation details.

## CI and laptop resource budget

WF-00 supplies the actual Windows workflow and build/test scripts. Their existence does not assert a passing pipeline. Maintain a stable required aggregate check if configured. Split independent checks only when it reduces elapsed time without duplicating large restores, publishes or fixture databases. Cancel superseded work where safe.

Use one coordinator for heavy laptop tasks across agents. Share bounded restore/build output where inputs match; do not create a restore/publish/cache per agent automatically. Prefer one reusable disposable backend fixture for a compatible run. Preserve referenced evidence and user trial data; cleanup targets known owned output, never blanket directory deletion.

The routine loop is affected tests -> candidate review -> required CI -> explicitly authorized merge. Broaden a run only for a concrete unbounded risk, changed shared dependency or required gate. An accepted baseline need not be rerun in full for an unrelated local screen edit.

## Evidence receipt schema

The implementation may choose Markdown or structured JSON, but the following fields are mandatory for relevant assertions:

| Field | Required content |
| --- | --- |
| Identity | Increment, case IDs, result, evidence label and time |
| Source | Candidate SHA; actual tested SHA; working-tree delta if execution was not from a clean commit |
| Backend | Repository SHA/build identity and fixture identity; no credentials or real production data |
| Inputs | Exact SDK/MSBuild/compiler, resolved package/lock identity, effective configuration and relevant feature flags |
| Environment | OS/build, architecture, Framework runtime, DPI/themes and interactive desktop availability |
| Execution | Actual commands/arguments, exit codes, discovered/executed test counts, output paths and workflow run/job/attempt when applicable |
| Outcome | Assertions observed, failure details, NOT_VERIFIED/NOT_APPLICABLE scope and residual limits |
| Provenance | Artifact path/URL and integrity identity when available; reused receipt/tested SHA, full delta and reuse rationale |
| Acceptance | Separate Owner acceptance message/date and reviewed identity, only when explicitly provided |

Never include passwords, cookies, CSRF values, private service configuration, raw business request bodies or dumps of the running editor in a receipt. A checked-in receipt may link to retained raw evidence; do not commit large binaries, test databases or unbounded diagnostic output to the repository.

## Closeout

Closeout identifies the final candidate and all applicable cases, with executed and reused evidence clearly separated. Documentation added after execution does not change an earlier tested SHA; verify the documentation delta and preserve the original identity. After merge, record main CI independently if it exists and is applicable. Do not synthesize main verification from the PR result or infer Owner acceptance from permission to implement.
