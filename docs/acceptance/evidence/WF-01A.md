# WF-01A — View binding qualification

Execution base `2ec5facc0d313604d9f40e07239e8cbf273deb32` was refreshed from origin/main. The full delta from planning base `dc89a35b4f6659b6644b4ffc3b3d7a928bc3ddc4` contains only the plan, spec, index and roadmap. WF-01 remains closed in its delivered scope. Its runtime-tested merge `e316f552b3f177e790ff1ef076791e3045c08c14` and CI belong to [WF-01](WF-01.md).

## Pre-run impact

| Cases | Execution | Affected boundary |
| --- | --- | --- |
| WF-BIND-01..03, 05 | Both modes, focused Unit | Actual Krypton controls, raw string properties, command eligibility, errors and UI dispatch |
| WF-BIND-04, 06 | Both modes, focused Unit | Page/handle lifetimes, cancellation, selection, navigation and Ribbon routing |
| WF-BIND-07, 09 | Complete Unit, including ShellTests, ShellDocumentTests and awaited STA tests | Shared shell, clean timeout and the original editor regressions |
| WF-BIND-08 | Exact lock regeneration, locked staged Release build and PackageProbe, plus desktop trial | Selected net48 asset, positive staged type activation and clone-only missing DLL |
| WF-BIND-10 | Reviewed comparison and final retained build, complete Unit, PackageProbe | Project-owned glue, dependency size and adoption surface |

Use the plan's Build-Client and Test-Client commands under `artifacts/WF01A` with distinct stages. Record hosted and manual desktop observations separately. Backend execution is outside this local fixture. Designer, platform gates, CI and Owner acceptance each retain separate status. No prior runtime result is reused as WF-01A execution.

## Execution

Qualification ran on the identities below. The retained configuration passed locally. CI and Owner disposition are tracked on the implementation PR.

### Package qualification

- The original checkout path produced CS1566 and NETSDK1004 with generated paths. All later commands ran through `W:` mapped to the same checkout.
- Red control: PackageProbe 8/9 at build `83b8d77099784991bf83e39ba77dfd40`, with the new case failing because the candidate report key was absent (`artifacts/WF01A/probe-red-02`).
- First candidate: PackageProbe 8/9 at build `6295a1c0756d40b5a9aa978763079ba1`. Reflection-only loads of the stage and clone conflicted in the test process. The corrected test compares the DLL hash to the test-output assembly and reads the informational version from that assembly.
- Corrected candidate: locked Release build `9e2a8a167e4c499389f3d5e66a5e19e6`, PackageProbe 9/9, zero failures/errors/skips/not-run. All three runs report base SHA `2ec5facc0d313604d9f40e07239e8cbf273deb32` with dirty inputs distinguished by receipt hashes. See `artifacts/WF01A/probe-t1b/runs/27985eb37a274068b77aec25f132833c`.
- Both lockfiles add only KGySoft 10.5.1. The selected `lib/net472` DLL reports assembly version 10.5.0.0, file version 10.5.1.0 and informational version 10.5.1. The staged process instantiated `CommandBindingsCollection`. Removing only the KGySoft DLL from a disposable clone produced a nonzero exit without a success report.

### Adapter and STA harness

- Red compile failed on the missing View binding contract. The initial runtime fixtures uncovered two Ribbon assumptions: the item stores its own Enabled value, while its renderer reads the attached command, and PerformClick requires a hosted Ribbon item. The tests now use an item in the real shell Ribbon and check its attached command and actual dispatch.
- Build `372f81f110554b13b04f240d81ce4e71` at `f330db34c8a5fd3142cb1ba1bc7a51adc560ca30` with dirty inputs. Focused binding 12/12 and ShellTests 3/3, including the awaited exception and live-fixture timeout with observed STA exit. Raw receipts `artifacts/WF01A/bind3/runs/2af571586820495989582d215a58eb14` and `artifacts/WF01A/sta/runs/8311b2f0a0b249c8aafe1c1b002748cb`.

### Evaluated Native and KGySoft modes

Evaluation SHA `647a2700fbcf0bdf96e3134b57ca964722300887`. The locked .NET SDK 10.0.116 Release build `d5c57a389fda4a3eb1611e5fbf8b553b` produced app SHA-256 `7fe45df1eb75075f1f1794c3683bc28f4206976560f35a0614a65366c72eda95` and input SHA-256 `744a635cf4b4bdbb58a4d14a583a2f0bcbb1c88081fdea2d657c539d12fe8aff`. Complete Unit **124/124**, zero errors, failures, skips or not-run. Raw results and identity at `artifacts/WF01A/eval4/runs/8106bd83fea34fe7817aa07955989fbc`. WF-BIND-08 package evidence retains the earlier execution identity above. Neither lock nor the runtime probe changed between that corrected stage and evaluation. The latter added the startup-report allowlist test and the trial UI.

The first lifecycle run was 19/20. WinForms retained an implicit BindingSource item subscription after disposal. The adapter now removes the binding and clears the owned one-item list before disposal. Lifecycle then passed 20/20 at build `dcd3d0f72f4a493badcb296eb514787e` (dirty inputs at `c963f31be7cee6066edb1a9d0db25901d80bcc8b`, `artifacts/WF01A/life2/runs/e71305beb8d847afb63a326da5f0b389`). The first complete run was 123/124 at `434945209484d5c9c585cf09859677bfa5deca8e` because an existing privacy test still expected the old exact report keys. The follow-up passed with the KGySoft identity fields included. See `artifacts/WF01A/eval` and `artifacts/WF01A/eval2`.

An interactive check found unlabeled page buttons and a clipped action row. The clipping regression measured 7 px of visible button height before the layout correction (test `TwoTrialPagesKeepCommandsAndInputIndependent`, `artifacts/WF01A/clip2-red`). The corrected row hosts the flow of Krypton buttons directly. The shared Load command supplies distinct Krypton button and Ribbon caption properties, and page-only commands supply their button caption. The full evaluated suite passed after both fixes.

| Case | Evaluated Native | Evaluated KGySoft | Observed contract |
| --- | --- | --- | --- |
| WF-BIND-01 | PASS | PASS | Initial model text, literal Vietnamese/comma/whitespace round trips, named/global notifications and target-local rebinding |
| WF-BIND-02 | PASS | PASS | Shared button/Ribbon command, active page routing, parameter changes, execution-time eligibility |
| WF-BIND-03 | PASS | PASS | Pending task, single dispatch, exactly one fault, preserved input and explicit retry |
| WF-BIND-04 | PARTIAL | PARTIAL | Executed assertions passed. Explicit Cancel and close/reopen each covered both outcomes. Selection change covered late success only and context change covered late fault only. A token-respecting loader and single-flight settlement were also exercised. |
| WF-BIND-05 | PASS | PASS | Worker CanExecuteChanged delivered on the UI thread; queued callback ignored after scope invalidation |
| WF-BIND-06 | PASS | PASS | 20 cycles returned subscriptions to baseline; independent pages and a recreated handle |
| WF-BIND-07 | PASS, shared shell | PASS, shared shell | Concurrent-draft promotion, pending grid text, invalid quantity/date, sorted lookup and legacy navigation/Save regressions |
| WF-BIND-08 | PASS for local stage and launch | PASS for local stage and launch | Exact locks, candidate type activation, removal control and local desktop launch. See the staged package identity and desktop notes |
| WF-BIND-09 | PASS for awaited exception and responsive timeout; shared early-close gap found in review | Same shared harness result | The evaluated build missed early shell exit with a pending callback. The retained harness has an additional regression and final execution |
| WF-BIND-10 | Comparison complete | Comparison complete | See recommendation and retained evidence |

### Desktop observation

Windows 11 Home Single Language x64, 26H2 build 26300.10248, Framework release 534296 (runner 4.8.10011.0, CLR 4.0.30319.42000), 96 DPI. The local desktop launcher copied the evaluated or staged app and used its normal ClientBootstrapper, manifest and binding configuration with separately scoped trial settings. The desktop checks used injected mouse and text input to the visible window. The hosted assertions above check exact whitespace, subscription counts and timing.

- Evaluated SHA `647a2700fbcf0bdf96e3134b57ca964722300887`: entered `  1, ` on the KGySoft page, started Load from the Ribbon and cancelled it while pending, and observed no result or error. Dark SparkleBlue kept the input. Loading B with the page button displayed one localized error and enabled retry. Switching to the WinForms page showed its own A result and original input. The Ribbon then started a WinForms request, which could be cancelled on that page. The light palette was Microsoft365Blue.
- Retained SHA `e82f6789680fb4845d83927314405dbc0bd94b03`: opened the WinForms page from a copy of the stage at `artifacts/WF01A/pkg-final-01`. Both palettes showed all three page actions. Started A via Ribbon, cancelled before settlement, then retried with the page button and saw the A result. The later retained verification adds an STA harness-only test and fix, so this desktop observation retains its original SHA.
- Windows 10, other DPI and monitor transitions, IME, physical hardware-keyboard coverage and Visual Studio Designer edit/save/reopen remain NOT_VERIFIED. The trial used local fixture data and provides no integration, recovery or updater gate evidence.

### Recommendation — RETAIN_NATIVE

Both property paths met the evaluated contract. A new input or label uses one `BindText` or `BindLabel` call with `nameof` in either mode. Native uses WinForms `DataBindings` for two-way text and a typed subscription for labels. KGySoft replaced the named property plumbing and event link with `AddTwoWayPropertyBinding`, `AddPropertyBinding` and an event collection. Its property path still needed a project-owned global notification handler and per-target disposal. Both modes produced an invalid-name error with the source type and property name through validation in the shared adapter.

The complete comparison included command execution, Enabled projection, exception observation, UI posting, page state and handle disposal. These responsibilities remained project-owned in both modes. Across ViewBindings, ToolkitCommandBinding, WinFormsDispatcher, BindingPreviewView and BindingPreviewViewModel, the two-path evaluator occupied 596 physical source lines and the retained native implementation occupies 547. That delta measures the removed optional path and selector, not two independent implementations. KGySoft replaced individual property/event operations but did not simplify this bounded system. NuGet added no transitive dependency and deployed one 1,233,920-byte DLL with SHA-256 `371ec9016704c1e0ce525900759b8c22bb3a807ef2b9b0067ee8ea6603f92f3d`. The retained stage omits that DLL and the two regenerated lockfiles match main at the comparison base. The local WinForms page and its scoped helper remain available in the catalogue.

### Independent review

The reviewer read base `2ec5facc0d313604d9f40e07239e8cbf273deb32` through retained runtime `e82f6789680fb4845d83927314405dbc0bd94b03`. Finding: closing the shell while an inspection callback still awaited could result in a false pass. `ClosingShellBeforeAwaitedInspectionCompletesFailsTheHarness` reproduced the missing exception on the original harness (`artifacts/WF01A/sta-exit-red`). The fix requires inspection completion at message-loop exit and preserves close exceptions. Deferred minor: the selection/context test pairs obsolete success with selection change and obsolete fault with context change. Explicit Cancel and close/reopen cover each completion outcome independently. Runtime, Designer, physical interaction and CI were outside the reviewer’s read-only scope and carry their own evidence.

### Original retained verification

Runtime and test SHA `bec26971fca77330b62e587dd1c82dec798c4d28` (clean checkout). Build receipt `artifacts/build/Release/runs/7b698c8fb2e04f7e87144ca10ca55125/build-receipt.json`. Input SHA-256 `4a51ea6956e197740259d57f43630e5c90c575f18343926ece3b56cb22cda2fe`. App SHA-256 `5f702c3c8e574c72b567b58b77ade61916da80e65cbc7559294d31f16a9c25ac`. Package manifest SHA-256 `d331bfbf4186c8eb3087a1bb365577308cdbb750d2485afe4e57a1a8275f48b1`. Host lock SHA-256 `8ed420c9fb49e5c6a920144f70a1edfb9ed661948aeb7bdb2b3b84aa5a93cbc6`. Test lock SHA-256 `30610ad3f9f6a31564266d9586795eb6d5617bcaed86888c29038b1c57867dae`.

| Executed command | Result | Raw result |
| --- | --- | --- |
| `pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory artifacts/WF01A/pkg-final-02` | Exit 0, net48 x64, zero compiler warnings/errors | Build receipt above |
| `pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -ResultsDirectory artifacts/WF01A/unit2` | 109/109, zero errors/failures/skips/not-run | `artifacts/WF01A/unit2/runs/7485ec52a85c4d1c9b3ef39c6ba2c304` |
| `pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory artifacts/WF01A/pkg-final-02 -ResultsDirectory artifacts/WF01A/probe2` | 8/8, zero errors/failures/skips/not-run | `artifacts/WF01A/probe2/runs/88bfe4b0ef704827ad3ba4a1c76ec7d8` |

The original retained run passed the executed WF-BIND-01..09 assertions for the native surface and shared regressions, including the review regression for early shell exit and the existing document-grid regressions. WF-BIND-10 records the comparison above. The earlier native stage passed 108/108 Unit and 8/8 PackageProbe at `e82f6789680fb4845d83927314405dbc0bd94b03` (build `0e1cb596ffc7429f9b126b2ef60d1e05`, `artifacts/WF01A/unit` and `artifacts/WF01A/probe`). The stage and its desktop evidence are preserved. Both local suites printed the existing xUnit XML switch deprecation. The documentation closeout follows the checked runtime SHA and changes only Markdown. PR CI and Owner acceptance are separate from this local record.

### PR #4 review follow-up impact

The review at `ab42db7bde6700618396e3e30edfc80e50e64f8b` identified two P2 gaps. WF-BIND-03 requires the command adapter to report a faulted task carrying `OperationCanceledException` and parameter-resolution failures once, while actual canceled tasks remain silent. WF-BIND-04 requires testing both completion outcomes after both ownership invalidations. The package graph, page composition, STA harness and document editor are outside the source delta. Run a locked Release build and focused command red control, then rerun complete Unit and PackageProbe on the retained candidate, including the original lifecycle scenarios and the expanded selection/context matrix. Verify the PR CI on the new head. Preserve the historical A/B and desktop execution SHAs.

### Retained verification after PR review

Red control at base `ab42db7bde6700618396e3e30edfc80e50e64f8b` with dirty test inputs and build `b22fb8889da4482081988fed05ac0795`: 8/10 focused ViewBindingTests passed. The faulted-task and parameter-resolution cases both failed because the error sink received nothing. The actual canceled-task case passed. See `artifacts/WF01A/review-red/runs/2222a55b175b4431aed6f3a4d765f9f4`.

The fix limits silent cancellation to the await of the command's own canceled task. An unexpected `OperationCanceledException` from parameter resolution or a faulted task reaches the same error sink as other failures. All four selection/context × late success/fault combinations passed. The stale operations publish neither a result nor an error, dispatch remains single-flight until settlement, and an explicit B request succeeds afterward. The earlier KGySoft and native comparison exercised two of those four combinations and retains that limitation.

Clean retained SHA `8e290c0bd7c1453f8ddaa6b8fe189f69dd136799`, net48 x64 Release, SDK 10.0.116. Build ID `d90ce677c2164cee83f31e5f11c80918`. Input SHA-256 `9c5d3fb1949e593efea30e0b3443cd15677f3e5882e53b5461162ed951fdd830`. App SHA-256 `dd57b5b99af93e44b9a6815cde8a55e671e6996aa9eb2e21c2e477771a6be2b7`. Both lock hashes match the original retained run. Desktop and Designer qualification retain their earlier scope and identities.

| Executed command | Result | Raw result |
| --- | --- | --- |
| `pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory artifacts/WF01A/pkg-review-01` | Exit 0, zero compiler warnings/errors | `artifacts/build/Release/runs/d90ce677c2164cee83f31e5f11c80918/build-receipt.json` |
| `pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -ResultsDirectory artifacts/WF01A/review-unit` | 114/114, zero errors/failures/skips/not-run | `artifacts/WF01A/review-unit/runs/0d6eb4350c92401a8d982070a43f8be7` |
| `pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory artifacts/WF01A/pkg-review-01 -ResultsDirectory artifacts/WF01A/review-probe` | 8/8, zero errors/failures/skips/not-run | `artifacts/WF01A/review-probe/runs/bd6282c4cce94758b1c647b471650886` |

The PR records CI for the exact pushed head. The follow-up evidence commit adds this record and restores the UTF-8 BOM in the edited sources. [PR #4 checks](https://github.com/chung6a8m/MyWHMS.WinForms/pull/4/checks).

## Closeout — 2026-12-11 (Asia/Bangkok)

The Owner explicitly selected merge of PR #4 at HEAD `0b9f7178`, main CI verification and closeout in the delivered scope, and instructed “Tôi phê duyệt. Thực hiện”. [Owner acceptance record](https://github.com/chung6a8m/MyWHMS.WinForms/pull/4#issuecomment-7595329782) binds the authorization to the exact reviewed candidate and **RETAIN_NATIVE**. The PR was marked ready and merged using an expected-head SHA check and a merge commit, preserving the reviewed history. This does not authorize release, deployment or implementation of WF-02.

| Identity or disposition | Recorded result |
| --- | --- |
| Execution base | `2ec5facc0d313604d9f40e07239e8cbf273deb32` |
| A/B evaluation | `647a2700fbcf0bdf96e3134b57ca964722300887`; Unit 124/124, earlier candidate PackageProbe 9/9 at its original dirty-input identity; preserve the original matrix limitation and staged/desktop identities above |
| Retained desktop observation | `e82f6789680fb4845d83927314405dbc0bd94b03`; Windows 11 build 26300.10248, 96 DPI, injected desktop input, Microsoft365Blue and SparkleBlue; original scope only |
| Original retained local verification | `bec26971fca77330b62e587dd1c82dec798c4d28`; Unit 109/109, PackageProbe 8/8 |
| Independent review round 1 | `ab42db7bde6700618396e3e30edfc80e50e64f8b`; [review 6284885702](https://github.com/chung6a8m/MyWHMS.WinForms/pull/4#pullrequestreview-6284885702), F4-01 and F4-02; [CI 48603325145](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48603325145) PASS 2/2, Unit 109/109, PackageProbe 8/8 |
| Retained review-fix LOCAL_VERIFIED | `8e290c0bd7c1453f8ddaa6b8fe189f69dd136799`; build `d90ce677c2164cee83f31e5f11c80918`, Unit 114/114, PackageProbe 8/8; original local receipts above |
| Reviewed / approved PR candidate | `0b9f7178859f16e7056e393d25fb77ce5200c7ca` |
| Independent review round 2 | [review 6285199494](https://github.com/chung6a8m/MyWHMS.WinForms/pull/4#pullrequestreview-6285199494): PASS in delivered scope; both P2 findings resolved; no new findings in the follow-up delta |
| Final PR CI | [run 48606164787](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48606164787), attempt 1; PR_CI_VERIFIED / PASS 2/2 on `0b9f7178859f16e7056e393d25fb77ce5200c7ca`; locked build `d2fd6d5fb6e748a2b86a8a6131115bb6`, Unit 114/114, PackageProbe 8/8; foundation job 149365567451, validate job 149366936971 |
| Merge / main implementation revision | [`ee6225b5c6dbfce5034c7873882fb0752968bf3c`](https://github.com/chung6a8m/MyWHMS.WinForms/commit/ee6225b5c6dbfce5034c7873882fb0752968bf3c) |
| Git tree identity | Both reviewed HEAD and merge commit have tree `4560134010a7575076cd8268f3bd4fa9319f6eaa`; full compare has no changed files |
| Main CI | [push run 48610138439](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48610138439), attempt 1, branch main, event push, exact merge SHA; MAIN_CI_VERIFIED / PASS 2/2. Windows net48 foundation job 149379923332: success; validate job 149381100606: success |
| Main build | Locked Release x64, SDK 10.0.116, clean checkout, build `37f35864ee3941d69fc491b44b0d927c`, successful at 17:57:05 UTC |
| Main Unit | 114/114, 0 failures; invocation `036cd51f5c7f4083b648a2cdb534eeb5`, 17:57:34 UTC |
| Main PackageProbe | 8/8, 0 failures; invocation `a1d14f54c0c44710ad6d5c3bcfe94d28`, 17:57:42 UTC |
| Main additional controls | Build inventory, repeated locked restore, changed-dependency rejection, evidence integrity controls (invocation `2bb4d837af234c67ac533efd219810a7`), runner failure propagation/restored success/zero-test rejection (invocation `35b3d85fe08a4360865de76d1d7f07a8`), staged missing-dependency control: PASS |
| PR artifact | [16433104747](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48606164787/artifacts/16433104747), 8,008,197 bytes, GitHub-reported SHA-256 `7d0ecf5e1d1e09ca608d86a09872118a7b246fe43b7aee516b50ba20725f159b`; expires 2026-12-24 |
| Main artifact | [16436875062](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48610138439/artifacts/16436875062), 8,008,200 bytes, GitHub-reported SHA-256 `d32872e64104497987d9541cd1c177b57f072a41f4a2466c2d30048ca361a142`; expires 2026-12-24 |
| Owner acceptance | **OWNER_ACCEPTED / CLOSED (delivered scope)**, 2026-12-11, following verified main CI |

The delta from local review-fix SHA `8e290c0b` to final PR HEAD is evidence Markdown and UTF-8 BOM restoration in three C# files only. PR and main CI were independently checked using job metadata and execution logs; source, build and test identities match their respective SHAs. Artifact metadata and reported digests were inspected, not ZIP contents or raw local receipts. No independent branch-protection or interactive desktop rerun is claimed. The documentation-only closeout commit is distinct from the tested merge SHA. Existing upload-artifact Node.js runtime deprecation is a non-blocking tooling observation.

**Accepted scope and binding decision:** RETAIN_NATIVE; retain CommunityToolkit.Mvvm, native WinForms string binding and explicit Krypton property/command projections, scoped dispatcher and deterministic lifetime handling. No KGySoft runtime dependency, lock changes, generic binding framework or automatic migration of existing views. F4-01 distinguishes genuinely canceled tasks from faulted tasks carrying OperationCanceledException and parameter failures; F4-02 covers all selection/context × late success/fault combinations with single-flight and retry assertions. Retained WF-BIND-01..09 hosted/staged checks and WF-BIND-10 comparison are accepted in their documented local scope. The earlier A/B evaluation retains the two-of-four selection/context coverage limitation and original receipt identities; later native test results are not KGySoft results.

**Outstanding qualifications:** G-FOUNDATION, G-WORKBENCH, G-EDITOR and G-RECOVERY remain OPEN. Windows 10, other Windows builds/DPI/monitor combinations, IME, extended physical keyboard/focus and palette cases, interactive configuration matrix and Visual Studio Designer edit/save/reopen remain NOT_VERIFIED where outstanding. The accepted local trial does not qualify real backend/session operations, business editor contracts, updater, deployment or production use. WF-02 is the next planned increment and remains PLANNED / NOT_VERIFIED. This closeout updates documentation and agent guidance only.
