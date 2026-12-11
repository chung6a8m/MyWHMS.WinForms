# WF-DESIGN-01 design approval, impact and evidence

Recorded: 2026-12-11 (Asia/Bangkok). Increment: **WF-DESIGN-01 — Designer resource preservation**.

**Current disposition. WF-DESIGN-01 — MERGED / OWNER_ACCEPTED / CLOSED (delivered scope only).** [PR #14](https://github.com/chung6a8m/MyWHMS.WinForms/pull/14); F14-01 CLOSED. DES-01..08 are qualified on the recorded Windows 11 / Visual Studio 2022 / 96-DPI environment. See the [closeout](#closeout--2026-12-11-asiabangkok) for exact local, PR and main CI identities. The historical WF-05 save-preservation FAIL remains in its original record. G-FOUNDATION remains OPEN.

Read the [specification](../../superpowers/specs/2026-12-11-wf-design-01-designer-resources.md), [implementation plan](../../superpowers/plans/2026-12-11-wf-design-01-designer-resources.md), [laptop procedure](../WF-DESIGN-01-LAPTOP.md) and [testing policy](../../engineering/TESTING_CI_POLICY.md).

## Owner direction and scope

The Owner approved the WF-DESIGN-01 proposal and requested that the necessary documents be committed on an independent PR. The approved approach separates ten runtime messages from WorkbenchForm's resources, adds explicit Form metadata and requires actual Visual Studio Save/reopen qualification with post-save resource/runtime checks.

The design was recorded on documentation [PR #13](https://github.com/chung6a8m/MyWHMS.WinForms/pull/13). The Owner then directed implementation in the current checkout without a worktree. WF-05 stays MERGED / OWNER_ACCEPTED / CLOSED for its delivered first-flow scope.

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
| Additional source-confirmed exposure | Eight Program startup/configuration keys in WorkbenchForm.resx | The plan identified exposure. Implementation review of the original raw patch confirmed deletion of all eight keys as well as both status keys. |
| Documentation PR identity / checks | Recorded by its GitHub commit, PR and CI | Documentation/source review remains distinct from DES runtime qualification |

## Impact plan for product implementation

The implementation starts from `edf380dd01e5ad85bc1a66de4d9c1a3883e0ef05`. The Form triplet matches the WF-05 trial source at that base. The full intervening delta includes the WF-06 through WF-09 product and staging changes, so the original patch serves as historical evidence only. The affected scope covers the Form resource and code, project metadata, BCL-only application resource access, early startup diagnostics and focused tests. The package trial expanded the scope to the redirected stderr writer and its matching test decoder. The Form's local constructor also restores ListView style inheritance after generated row serialization. Package pins, shared Form/theme classes, build scripts and backend contracts have zero implementation delta.

| Case / gate scope | Required candidate work | Reuse boundary |
| --- | --- | --- |
| DES-01/02; Designer part of WF-BASE-05 | Actual supported-IDE opening and two dirty edit/save/close/reopen cycles | Earlier builds or headless tests cannot substitute |
| DES-03/04; resource/runtime and WF-BASE-07 subset | Built ten-key resource/value/format/culture checks; actual status rendering and configuration-error formatting | Test the candidate resource manifest and consumers |
| DES-05; WF-UI-02/04/05/10 subsets | Preserve central font, DPI convention, layout, collections, Reset and cleanup through Save | Broaden if AppForm/theme or other shared product inputs change |
| DES-06; WF-BASE-03/07 subsets | Staged diagnostics, message contents, no-window/exit-code behavior and incomplete-dependency control | Stage must match the post-save candidate build |
| DES-07/08 | Locked build, affected tests, configured PR CI and provenance | No conversion of source/docs review into runtime PASS |
| Backend and first-flow business qualification | NOT_APPLICABLE for this client-only resource and preview delta | No backend execution or inherited backend result is used for these DES cases. |

## Candidate execution register

The [spec](../../superpowers/specs/2026-12-11-wf-design-01-designer-resources.md#6-acceptance-matrix) defines the cases. The raw IDE trial started from clean commit `c90f1fe5043885161396e3a1656e0f2784548ac0`. The final Windows runtime/stage build used product commit `9c8c7bbec654719fb602a8ded049fc90aa456426` with the exact saved cycle 2 files still present. The intervening commits only changed Program's diagnostic output, the code outside `InitializeComponent` that resets ListView row styles, and their tests. The post-save patch, source receipts and clean PR CI retain separate identities.

| Case | Required observation | Current result | Actual tested identity / raw evidence |
| --- | --- | --- | --- |
| DES-01 | Designer opens with committed metadata | PASS | `Shift+F7` on `WorkbenchForm.cs` opened the classic Designer. The Krypton inputs, tabs, list and Reset were visible. |
| DES-02 | Two dirty Save/reopen cycles preserve resources and layout edits | PASS | Set Form width 956 → 974 in Properties, saved, closed and reopened. Restored 974 → 956 with the Designer sizing handle, saved, closed and reopened again. The property grid showed each intended value. Both saves preserved the application resource bytes. |
| DES-03 | Built runtime resource values, formats and culture fallback | PASS | 7/7 resource tests on the post-save assembly, including all ten original values, four formatter routes and `vi-VN`/`en-US` fallback. The missing-key control reached the expected assertion. |
| DES-04 | Local constructors and correctly rendered preview controls | PASS | 2/2 hosted tests. The staged Shell Preview rendered the two Vietnamese status messages with absent and valid local settings, the accessibility names, both ordered choices and three rows. |
| DES-05 | Font/DPI/layout/Reset/disposal preservation | PASS at 96 DPI | Generated source retains DPI scaling, resource data retains `96, 96`, and the hosted regression asserts shared font/color inheritance, Reset and detachment. In the staged Preview, the 820×600 minimum showed all inputs, list and Reset with no overflow. The input container retained AutoScroll. Tab order and clearing typed Vietnamese text were observed. |
| DES-06 | Useful staged diagnostics and startup failure behavior | PASS | 9/9 PackageProbe tests. All invalid cases exited 64 with readable Vietnamese stderr, including a clone without Krypton.Toolkit. The clone without Krypton.Workspace exited 1 with the localized probe failure. No window or success report on failures. The stage inventory and output privacy checks passed. |
| DES-07 | Implementation locked build, affected tests and PR CI | PASS | Post-save Release x64 locked build completed with zero warnings and errors. Clean product SHA passed Windows net48 foundation and validate. |
| DES-08 | Complete implementation/IDE evidence provenance | PASS | Trial, post-save and PR identities are distinct. Raw archive and CI artifact identities are below. |

## Local receipts and environment

Executed on 2026-12-11 (Asia/Bangkok), Windows 11 Home Single Language x64 build `26300`, Framework release `534296`, runner runtime `4.8.10011.0`, PowerShell `7.7.0`, and a single 96-DPI screen. Visual Studio Community 2022 `17.14.45` (`17.14.37906.3`) ran the classic in-process Designer under Debug x64 with `Localizable=True` and `Language=(Default)`. IDE MSBuild was `17.14.60.43110`. Locked verification used Release x64, SDK `10.0.116`, CLI MSBuild `18.0.38.57010` and C# compiler `5.0.0-2.26569.110 (70751fcf)`. The staged Preview ran in Microsoft365Blue and SparkleBlue with disposable configuration in an isolated profile. Windows 10, additional display scales, overflow requiring a scrollbar and mixed-DPI monitors remain NOT_VERIFIED.

| Artifact / input | Identity |
| --- | --- |
| Cycle 1 patch | `c0e6075c7d85c46b842e9973b11b53fd1b38a74878b413a1931d5fd2d2ca5295` |
| Cycle 2 / final post-save patch | `6f2782f0804f6530382a33d30b872be16269f4456f13466791ffb16dcf37be02` |
| `ApplicationStrings.resx` before and after both saves | `fafa25502ca07b7af4e20ba102a268e03ebc55a30597e9570fab2413de6a44db` |
| Post-save build ID and effective inputs | `23294c7b2ce3416e86caa118fd34c71b` / `45edcd53d8ceaada17a84b78d65c999e141c2fa5d9890b15d2cd5793c3b72ca9` |
| Application and test executable SHA-256 | `6d353c00a3f4f87ed705902708be870d966aec073f4dcc16a0293e1d1be0920b` / `333eedc9dd6b1e7ca98e61c2f244035964b2583718b99f5b68277e9cf952d906` |
| Stage inventory and manifest SHA-256 | `da5a7cc842503ecff8c459be8cfbbc38233dab2b308cc837485118c7b3a4edda` / `02f756a4f8d5bced99dcb19ec13150fdc8d12dfe9faf40c8dc78bf0986d025f8` |
| Application and test lockfile SHA-256 | `8ed420c9fb49e5c6a920144f70a1edfb9ed661948aeb7bdb2b3b84aa5a93cbc6` / `30610ad3f9f6a31564266d9586795eb6d5617bcaed86888c29038b1c57867dae` |
| Raw local archive | `artifacts/WFD01/WF-DESIGN-01-evidence.zip`, SHA-256 `d6d40f34dd6b5bfe48c5262e56bf57ec81b5e73ffcbc2b0fe8453e10da6019b8` |

After the second save, all 217 Designer resource data/metadata entries matched the committed representation. The Designer code and resource file differed in whitespace only. The width was restored in the IDE. After the post-save build and tests, the whitespace-only trial diff was archived and restored in the checkout. The current PR contains the stable formatting, with the original tested dirty identity recorded above.

Commands ran from the repository root. Raw `candidate-build.json`, test receipts, result XML and bounded diagnostics are retained in the archive. Every passing test invocation recorded exit 0 with zero failures, errors, skipped and not-run cases.

```powershell
pwsh -NoProfile -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory artifacts/WFD01/pkg-v
./scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Bootstrap.ApplicationResourceTests.*' -ResultsDirectory artifacts/WFD01/rv
./scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.WorkbenchDesignerTests.*' -ResultsDirectory artifacts/WFD01/uv
./scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory artifacts/WFD01/pkg-v -ResultsDirectory artifacts/WFD01/pv
```

The runner invocation IDs for `rv`, `uv` and `pv` were `16e691b0b60f4d86bb5525222ccb6347`, `f410c2dcdba941eea4bad8506172c828` and `773243dfa31c48bda6a7f5e344fb0313`. The test-output inventory SHA-256 was `898ef018b5770e3dd4f25b9a3229c19c0207006191fe76dc856e51da2ac29bae` for all three.

## Regressions and review

| Observation | Original execution | Resolution |
| --- | --- | --- |
| Missing application manifest | `edf380d` plus `red.patch` (`d9a93cee6b10c8a23ed836b3d9cc4acfa57dcf59e043ca93c6d7e6e96754ab25`), build `4d8c8f7201be481898891af338101dc2`, 1 test with the expected assertion failure | Independent string assertions passed after migration. |
| Deliberately removed `ConfiguredStatus` | `b33b98b` plus `missing-key.patch` (`55da42bdea0b5d71833fa90cbf6feced44f3d55218b3317f9c8da4d65b83b6b9`), build `bbb479c4e4a5456697ceb67728b0108f`, runner exit 1 and exact missing-key assertion | Restored original bytes, then built and tested fresh outputs. An incremental attempt after restoring a file with its old timestamp reused the earlier `.resources` output. The final stage used a unique output directory. |
| Redirected diagnostics lost Vietnamese diacritics | `c90f1fe` plus cycle 2 patch, build `670965b41f8b494e8547af57105a22cb`, PackageProbe 3/9. The baseline code page substituted characters before the harness matched its fixed allowlist. | `b33b98b` writes redirected stderr in UTF-8 and the harness reads it as UTF-8. The allowlist and redaction stayed intact. PackageProbe passed 9/9 on `b33b98b` plus cycle 2 and again on the final product candidate. |
| List row styles were captured in Designer serialization | `b33b98b` plus `style-red.patch` (`3aa84a276aa53fcc0fc7c45b2d09957df70de5b549c31835db090afd25b6aa5e`), build `449cfe58792a4df4b8db677b64c9217c`. The hosted assertion found 9pt Segoe UI instead of 10.5pt. | `9c8c7bb` resets row style inheritance during local construction while preserving Designer-managed text. The hosted regression passed on the final fresh stage. |

Independent source review covered `c90f1fe` against `edf380d` and found the redirected encoding and ListView style issues. Both fixes have failing and passing receipts. Visual Studio generated a local `.csproj.user` import that the build-inventory guard rejected. The file was preserved under `artifacts/WFD01` before the locked CLI builds, leaving the inventory check active.

## Review and closeout boundary

Implementation PR #14 is **PR_CI_VERIFIED** on clean `9c8c7bbec654719fb602a8ded049fc90aa456426`, run `48815504194`, attempt `1`. Windows net48 foundation job `150089982684` and validate job `150092160104` passed. The locked CI build ID was `031d1061e7f9418981374bb2a992b4c7`. It recorded 226/226 Unit and 9/9 PackageProbe tests plus the inventory, locked-restore and runner controls. The run uploaded artifact `16538276915` with SHA-256 `9fd007819f8d7acf761dd10a289d7b3ba9ef532eddc0d196b3d62561aae1fe13`. [Draft PR #14](https://github.com/chung6a8m/MyWHMS.WinForms/pull/14) · [CI run](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48815504194)

The full delta after the tested clean product commit consists of Markdown evidence and status updates. The original local and CI executions keep their tested identities. The historical WF-05 FAIL remains visible. Owner acceptance, merge and main CI remain pending.

## Closeout — 2026-12-11 (Asia/Bangkok)

Status: **WF-DESIGN-01 — MERGED / OWNER_ACCEPTED / CLOSED (delivered scope only).** F14-01 CLOSED; no outstanding blocking review findings. The accepted scope is DES-01..08, the representative WorkbenchForm Designer portion of WF-BASE-05 and the directly affected startup/resource/UI subsets. G-FOUNDATION and all previously open whole-product gates remain OPEN. No production release or additional product implementation is authorized by this closeout.

| Item | Evidence |
| --- | --- |
| Owner acceptance | [Explicit Owner authorization](https://github.com/chung6a8m/MyWHMS.WinForms/pull/14#issuecomment-7626405060): “Tôi phê duyệt merge PR #14 tại HEAD e7f83f83 và closeout WF-DESIGN-01 trong phạm vi đã triển khai.” |
| Approved HEAD | `e7f83f83376fd7fe18de874049dd60b731d7a09b` |
| Independent review | [Round 1](https://github.com/chung6a8m/MyWHMS.WinForms/pull/14#issuecomment-7626184764) identified F14-01, raw laptop evidence handoff; [round 2](https://github.com/chung6a8m/MyWHMS.WinForms/pull/14#issuecomment-7626365254) closed it after independent review of the Owner-supplied archive. No remaining blocking finding. |
| Final PR CI | [48816828612](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48816828612), attempt 1, exact approved HEAD, PASS 2/2; Windows job `150094668484`, validate job `150096797243`. Locked Release build `cf0038b6cfbf417c93cec190aad62d1a`, SDK 10.0.116, net48 x64, clean checkout, zero build warnings/errors. Unit 226/226 (invocation `2dc883ff3295466b89d4dc4faa5ec245`), PackageProbe 9/9 (invocation `670a83d008ff43c4a1ea1c4947bf13bd`), zero errors/failures/skips/not-run; expected negative runner controls passed. |
| PR artifact | [16538787952](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48816828612/artifacts/16538787952), 8,363,786 bytes, SHA-256 `3f58a6a2793b4d7c48fd8118058754828038247e46d5cda7e1aad5a550c6f18a`, expires 2026-12-25 15:46:43 UTC. |
| Merge | [PR #14](https://github.com/chung6a8m/MyWHMS.WinForms/pull/14), exact approved HEAD enforced; merge commit [`deaacbc6c1111e076686b105fe6eb89e64833f75`](https://github.com/chung6a8m/MyWHMS.WinForms/commit/deaacbc6c1111e076686b105fe6eb89e64833f75), merged 2026-12-11 15:58:54 UTC. GitHub comparison has zero changed files; both commits have identical Git tree `a36bea6f9d128561b1f9858c7a71c8e03314b9ee`. |
| Main CI | [48819716195](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48819716195), attempt 1, push on main at exact merge SHA; **MAIN_CI_VERIFIED / PASS 2/2**, completed SUCCESS (updated 2026-12-11 16:02:31 UTC). [Windows job 150104964637](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48819716195/job/150104964637) and [validate job 150107299963](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48819716195/job/150107299963) passed. |
| Main locked Release build | `4b7913368f9c489eb8b3ce6d0cfe13a1`, tested source `deaacbc6c1111e076686b105fe6eb89e64833f75`, SDK 10.0.116, net48 x64, clean checkout, zero warnings/errors. |
| Main Unit | 226/226, zero failures/errors/skips/not-run; invocation `e4d30256561f45249c9ffc497f7670b7`. |
| Main PackageProbe | 9/9, zero failures/errors/skips/not-run; invocation `a443c270a4da41e68e46eec38737f8ad`. |
| Main integrity/runner controls | Evidence integrity invocation `cd8b50a2a8304b57aec2c9befa5d751b`; failure propagation, restored success and zero-test rejection invocation `e61ba110d43f4300a3d0e7c9617be47e`, PASS. |
| Main artifact | [16543600092](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48819716195/artifacts/16543600092), 8,363,821 bytes, SHA-256 `08da70b1c96c7d435bd583db4f38fb1573e3a6f6af24b4ead5747292f45c958c`, matching upload log; expires 2026-12-25 16:02:20 UTC. |

**F14-01 closure and raw local evidence.** The Owner supplied `WF-DESIGN-01-evidence.zip` directly to the reviewer. Its computed SHA-256 `d6d40f34dd6b5bfe48c5262e56bf57ec81b5e73ffcbc2b0fe8453e10da6019b8`, size 175,994 bytes, 138 entries and ZIP CRC integrity matched the receipt. The archive remains with the Owner and in the conversation attachment, not in the repository or a GitHub artifact. The review examined both real dirty cycle patches/maps, interactive observation record, build/test receipts, xUnit XML and process-launch evidence. Cycle 1 changed width by 18 px; cycle 2 restored it and the final patch differs only in whitespace. All ten application resource values/placeholder maps remained byte-identical. Both patch digests and clean preimage blob identities matched; the 217-entry comparison and final input inventory are recorded above. Review of the archived negative controls found the expected missing-manifest, missing-key, row-font and redirected-diagnostic assertion failures, followed by the final passing tests. No new IDE trial was performed by the reviewer.

**Local evidence and reuse.** Actual IDE starting source `c90f1fe5043885161396e3a1656e0f2784548ac0`; local runtime/build source `9c8c7bbec654719fb602a8ded049fc90aa456426` plus cycle 2 dirty patch SHA-256 `6f2782f0804f6530382a33d30b872be16269f4456f13466791ffb16dcf37be02`. Locked local build `23294c7b2ce3416e86caa118fd34c71b`, effective inputs `45edcd53d8ceaada17a84b78d65c999e141c2fa5d9890b15d2cd5793c3b72ca9`; resource 7/7, hosted Preview 2/2, PackageProbe 9/9. The full `c90f1fe..9c8c7bb` delta changed Program, WorkbenchForm.cs and two focused test/harness files, not the saved Designer inputs. The original local dirty patch and clean product CI retain their original tested identities. The full `9c8c7bb..e7f83f8` delta consists of seven Markdown files; the merge has the identical tree as approved HEAD. Final PR and main CI are distinct actual executions. No local execution is relabeled as final HEAD, merge or documentation-commit execution. Backend qualification is NOT_APPLICABLE for the bounded client-only resource/preview change.

**Accepted case dispositions (bounded scope):**

| Case | Disposition |
| --- | --- |
| DES-01 | PASS — real VS 2022 Designer opening with committed metadata. |
| DES-02 | PASS — two dirty Save/reopen cycles, intended widths preserved, unchanged application resource maps. |
| DES-03 | PASS — seven resource tests, ten original runtime values, formatting and neutral fallback; no actual English localization claimed. |
| DES-04 | PASS — both constructor states and representative staged Preview observations, ordered controls and accessibility names. |
| DES-05 | PASS at 96 DPI — font/palette inheritance, recorded minimum-size layout, Tab/Reset, binding and disposal; actual scrollbar-overflow and additional DPI/monitor states remain NOT_VERIFIED. |
| DES-06 | PASS — localized redirected diagnostics and exact exit behavior; incomplete-dependency controls and bounded/redacted capture retained. |
| DES-07 | PASS — original post-save locked local build and affected suites; separately verified final PR and main CI. |
| DES-08 | PASS — original source, dirty patch, local archive, build/test/package and CI identities retained; independent review F14-01 closed. |

**Remaining qualification:** Windows 10, additional display scales, mixed-DPI monitors and actual overflow requiring a scrollbar remain NOT_VERIFIED. Historical WF-05 save-preservation FAIL is retained, not rewritten. The PackageProbe long-path harness limitation and all other outstanding cases remain tracked. G-FOUNDATION stays OPEN. WF-L10N-01 now has the accepted resource-ownership prerequisite; language switching and genuine English UI remain PLANNED / NOT_VERIFIED pending their own implementation and qualification. WF-ICON-01 remains a separate planned increment.

**Independent verification boundary:** raw local archive and receipts were reviewed in round 2, including archive digest, patches/maps and XML; binary hashes were cross-checked between receipts, not recomputed from executables absent from the archive. Closeout inspected exact commit/tree comparison, PR/main workflow/job metadata, raw CI logs and artifact metadata/digests. CI artifact ZIP contents and branch-protection policy were not independently verified. This documentation-only closeout is separate from the tested merge SHA and does not claim new runtime execution.
