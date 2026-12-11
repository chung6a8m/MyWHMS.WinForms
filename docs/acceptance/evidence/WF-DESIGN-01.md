# WF-DESIGN-01 design approval, impact and evidence

Recorded: 2026-12-11 (Asia/Bangkok). Increment: **WF-DESIGN-01 — Designer resource preservation**.

**Current disposition:** design approved; documentation prepared for an independent PR. Product implementation is **PLANNED** and all new DES-01..08 executions are **NOT_VERIFIED**. The known WF-05 Designer save-preservation defect remains **FAIL**. This document does not close WF-BASE-05 or G-FOUNDATION.

Read the [specification](../../superpowers/specs/2026-12-11-wf-design-01-designer-resources.md), [implementation plan](../../superpowers/plans/2026-12-11-wf-design-01-designer-resources.md), [laptop procedure](../WF-DESIGN-01-LAPTOP.md) and [testing policy](../../engineering/TESTING_CI_POLICY.md).

## Owner direction and scope

The Owner approved the WF-DESIGN-01 proposal and requested that the necessary documents be committed on an independent PR. The approved approach separates ten runtime messages from WorkbenchForm's resources, adds explicit Form metadata and requires actual Visual Studio Save/reopen qualification with post-save resource/runtime checks.

This planning PR changes Markdown documentation only. It does not execute the product remediation, claim successful Designer behavior or confer implementation acceptance/merge authorization. WF-05 stays MERGED / OWNER_ACCEPTED / CLOSED for its delivered first-flow scope; this follow-up owns the separate Designer defect.

## Subsequent localization dependency

The Owner subsequently approved WF-L10N-01 and requested its planning documents on PR #13. The [localization evidence](WF-L10N-01.md) records that separate scope and its initial NOT_VERIFIED cases. WF-DESIGN-01 establishes resource ownership first; adding English later changes the `en-US` test expectation from neutral fallback to genuine translation. Neutral Vietnamese values, Designer preservation and all historical tested identities remain unchanged. No implementation or runtime acceptance follows from putting both dossiers on the same planning PR.

## Source and historical evidence

| Item | Actual identity / result | Boundary |
| --- | --- | --- |
| Source inspected for this plan | `chung6a8m/MyWHMS.WinForms@b5a4226cd01991fd5f2f484ddba7c4b1cb78e601`; SOURCE_REVIEWED | Source/documents only; no new Windows execution |
| Original WF-05 local source | `fa93454686a45f655deb67fae6ef967684b02418` | Historical receipt; not relabeled as execution on the planning source |
| Original IDE observation | Visual Studio Community 2022 `17.14.37906.3`; temporary Form subtype enabled Designer; Save preservation FAIL | Observation reported in [WF-05](WF-05.md#designer-observation); isolated changes were reverted |
| Observed deleted keys | `UnconfiguredStatus`, `ConfiguredStatus` | Only these two deletions are explicitly recorded in that observation |
| Original raw trial reference | `artifacts/WF05/designer/trial.patch`; SHA-256 `a72a95f262ea1544d7f215912b4542df95dcca898a543061972b8f61b7fa5b877` | Reference/digest inherited from WF-05; the planning work did not independently read or execute the raw patch |
| Additional source-confirmed exposure | Eight Program startup/configuration keys in WorkbenchForm.resx | Exposure identified by source, not a claim of eight additional observed deletions |
| Documentation PR identity / checks | Recorded by its GitHub commit, PR and CI | Documentation/source review remains distinct from DES runtime qualification |

## Impact plan for product implementation

The future candidate changes the Form resource/Designer triplet, application resource access, early-startup message routing and Form project metadata. It adds focused resource/preview tests and strengthens existing package diagnostic assertions. ApplicationText is BCL-only; backend contracts, package pins, shared theme/base controls and test/build harness behavior are not planned changes.

| Case / gate scope | Required candidate work | Reuse boundary |
| --- | --- | --- |
| DES-01/02; Designer part of WF-BASE-05 | Actual supported-IDE opening and two dirty edit/save/close/reopen cycles | Earlier builds or headless tests cannot substitute |
| DES-03/04; resource/runtime and WF-BASE-07 subset | Built ten-key resource/value/format/culture checks; actual status rendering and configuration-error formatting | Test the candidate resource manifest and consumers |
| DES-05; WF-UI-02/04/05/10 subsets | Preserve central font, DPI convention, layout, collections, Reset and cleanup through Save | Broaden if AppForm/theme or other shared product inputs change |
| DES-06; WF-BASE-03/07 subsets | Staged diagnostics, message contents, no-window/exit-code behavior and incomplete-dependency control | Stage must match the post-save candidate build |
| DES-07/08 | Locked build, affected tests, configured PR CI and provenance | No conversion of source/docs review into runtime PASS |
| Backend and first-flow business qualification | No new execution required for the planned client-only resource delta | Existing results retain original client/backend SHAs; justify reuse against the full implementation delta if cited |

Record the actual implementation base/candidate before execution. The planning source above is not a frozen future implementation base. Update this impact analysis if the real delta differs.

## Candidate execution register

The acceptance definitions live in the [spec](../../superpowers/specs/2026-12-11-wf-design-01-designer-resources.md#6-acceptance-matrix). These rows are initial dispositions, not test receipts.

| Case | Required observation | Current result | Actual tested identity / raw evidence |
| --- | --- | --- | --- |
| DES-01 | Designer opens with committed metadata | NOT_VERIFIED | Not executed in planning PR |
| DES-02 | Two dirty Save/reopen cycles preserve resources and layout edits | NOT_VERIFIED | Historical baseline FAIL remains separate |
| DES-03 | Built runtime resource values, formats and culture fallback | NOT_VERIFIED | Not executed in planning PR |
| DES-04 | Local constructors and correctly rendered preview controls | NOT_VERIFIED | Not executed in planning PR |
| DES-05 | Font/DPI/layout/Reset/disposal preservation | NOT_VERIFIED | Not executed in planning PR |
| DES-06 | Useful staged diagnostics and unchanged startup failure behavior | NOT_VERIFIED | Not executed in planning PR |
| DES-07 | Implementation locked build, affected tests and PR CI | NOT_VERIFIED | Planning CI is not implementation qualification |
| DES-08 | Complete implementation/IDE evidence provenance | NOT_VERIFIED | No implementation receipt yet |

## Required receipt when checks execute

For each actual run, record case ID/result; candidate and tested source SHA; clean/dirty state and patch SHA-256; before/after application resource map and Designer diff; Windows build/architecture; Framework release/runtime; VS build and Designer mode; IDE/CLI MSBuild, SDK/compiler and package lock identities; DPI/palette; exact command or interaction; build ID/input digest and application/test/package hashes; discovered/executed counts and exit status; raw receipt path or retained archive URL and digest. Record the deliberate missing-key control as an expected assertion failure with its own dirty inputs.

Build the source after Save before restoring trial changes. A later documentation-only commit can reuse those results with their original tested identity and full-delta justification. A product change after execution requires affected requalification. Keep referenced raw diffs/receipts available; do not commit packages, caches, screenshots of secrets or user configuration to the repository.

## Review and closeout boundary

Independent documentation review and planning PR CI are recorded on that PR. The current workflow runs Windows net48 foundation and validate for every PR; a successful planning run remains separate from the unexecuted implementation/Designer checks above.

Implementation review, local Designer verification, PR CI, Owner acceptance and any authorized merge/main CI are separate records to append when they exist. Successful remediation closes the named defect and the verified Designer portion of WF-BASE-05 on the recorded environment. Other G-FOUNDATION/platform cases remain open; historical WF-05 FAIL and its original tested identities remain visible with a link to the new resolution.
