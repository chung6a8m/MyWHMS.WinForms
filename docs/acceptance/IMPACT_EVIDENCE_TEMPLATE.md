# Impact and evidence record template

Copy into the increment's evidence entry and replace placeholders with actual values. This file is a template; it asserts no PASS.

## Identity and scope

| Field | Actual value |
| --- | --- |
| Increment / PR | To be recorded by implementer |
| Candidate commit SHA | To be recorded |
| Backend source / running artifact identity | To be recorded; distinguish source from actual binary |
| Base / comparison SHAs | To be recorded |
| Dependency lock / effective toolchain | To be recorded |
| OS build / process architecture / DPI / palette | To be recorded for applicable checks |
| Product change and affected shared components | Concrete delta, not just a file-count classification |
| Out-of-scope behavior | State the actual boundaries |

## Impact analysis before execution

List affected user flows, API/DTO/auth boundaries, binding/editor behaviors, resource/dependency/Designer changes, package/update effects and test-harness changes. State which checks must execute on the candidate and why any earlier evidence remains applicable across the **entire** delta from its tested SHA. Broaden execution if this cannot be bounded.

| Acceptance case / gate | Candidate execution or reuse | Reason and affected/unaffected boundary |
| --- | --- | --- |
| Replace with real case | Choose explicitly | Explain |

## Actual execution

| Case | Tested SHA / artifact | Command or interaction | Expected / observed | Result | Raw evidence |
| --- | --- | --- | --- | --- | --- |
| Replace with real case | Actual identity | Exact command or steps | Observable assertions | NOT_VERIFIED until run | File/CI URL/hash |

Failed and blocked cases remain visible. A successful build does not prove Designer, UI, server authorization or update behavior. A skipped job is not a passing execution. Do not record fake runtime receipts for a documentation-only PR.

## Reused evidence

| Case | Original tested SHA / artifact | Receipt URL and integrity | Full delta to candidate | Why unaffected / limitations |
| --- | --- | --- | --- | --- |
| Replace when reuse exists | Preserve original | Actual source | Explicit comparison | Justification |

The candidate may have a composite qualification record; individual reused results retain their original tested identity. Never re-label them as executed on final HEAD.

## Review and closeout

Record actual reviewed SHA and findings/resolution, applicable CI run IDs with their tested SHA, any separate merge/main CI receipt, Owner acceptance only when explicitly given, known limitations and next scope. Required checks, review, merge authorization and product acceptance are separate facts. An unavailable runner or absent interactive Windows session is a verification limit, not an exception converted to PASS.
