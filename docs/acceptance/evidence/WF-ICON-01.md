# WF-ICON-01 design approval, impact and evidence

Recorded: 2026-12-11 (Asia/Bangkok). Increment: **WF-ICON-01 — Ribbon and Navigation icons**.

**Original design disposition:** option A selected and design approved; documentation was added to the existing [PR #13](https://github.com/chung6a8m/MyWHMS.WinForms/pull/13) at the Owner's request. Product implementation is **PLANNED**. ICON-01..08 executions are **NOT_VERIFIED**. No artwork export, product icon integration or actual Windows rendering result is claimed by this planning work.

Read the [specification](../../superpowers/specs/2026-12-11-wf-icon-01-ribbon-navigation.md#8-acceptance-matrix), [implementation plan](../../superpowers/plans/2026-12-11-wf-icon-01-ribbon-navigation.md), [icon map](../../ui/WF-ICON-01-ICON-MAP.md), [laptop procedure](../WF-ICON-01-LAPTOP.md), [Owner decision](../../decisions/OWNER_DECISIONS.md#approved-follow-up--wf-icon-01) and [testing policy](../../engineering/TESTING_CI_POLICY.md).

## Owner direction and scope

The Owner selected **Microsoft Fluent UI System Icons Regular** for existing Ribbon commands and Navigation roots/items, with small icons alongside text, the current compact Medium Ribbon and theme-aware transparent PNG delivery. The accepted direction includes stable semantic identities, source/license provenance and an 8–12-icon actual Windows trial before completing the set. The initial map proposes twelve trial glyphs and eight remaining glyphs, covering 62 current possible UI slots through 20 shared IconIds. Actual permissions continue to determine visible leaves.

The Owner authorized committing the necessary documents to PR #13. This records design/documentation acceptance; it does not assert completed implementation, runtime acceptance, merge or publication. DESIGN, L10N and ICON share this planning PR while retaining separate implementation and evidence records.

## Source findings and identity

| Item | Source-reviewed finding | Evidence boundary |
| --- | --- | --- |
| Product source | `chung6a8m/MyWHMS.WinForms@b5a4226cd01991fd5f2f484ddba7c4b1cb78e601` | SOURCE_REVIEWED; no new Windows execution |
| Existing PR #13 parent | `2af54e76944122e3d24c9f61350473f603fc7ebc` | DESIGN/L10N documentation; product source equals the inspected main |
| Ribbon | 15 ordinary commands plus optional UpdateCheck; helper and separate binding-load button have no assigned images, groups remain Medium | Small ImageSmall integration required; source count is reconciled against each actual implementation candidate |
| Navigation | Seven roots and 39 potential leaves; ImageList is not assigned, route Tags and permission-filtered populations already exist | Icons must follow all population paths and current authorization; the union is not one account's visible menu |
| Stable map | Complete baseline map uses 20 semantic IDs; Update is distinct from Refresh | A reviewed map is not compiled-resource or interaction PASS |
| Artwork source | Official Fluent commit `e4d15eae757a9b04c9b22186c0b1806f7a7134cc`; 20 native-16 Regular paths/blob identities and native-20 counterparts inspected | Pin/path availability and SVG properties only; copied-file SHA-256/export/visual evidence remain pending |
| License provenance | Pinned MIT LICENSE blob `bc9c36b28f467f7006c4e5f1be4ca0a1a0b895f3` and NOTICE blob `c67aa7958e681d0fd131167c0b47992cee30dbdb` | Git blob IDs are not raw file SHA-256; copy/preserve/attribute during actual adoption |
| Krypton image behavior | Inspected Toolkit/Ribbon source at `0a92d7e9db4ee43a97b0321462f4c109c60f6cc7`: small logical slot 16, supplied image plus disabled transformation, distinct selected tree key path | API/source review does not prove actual palette contrast or mixed-monitor behavior |
| Theme/expansion | ClientTheme chooses Microsoft365Blue/SparkleBlue; explicit ShellForm.ApplyTheme expands the discovered tree | New image-only refresh preserves state without adding a new expansion policy |
| Build inputs | Current BuildInputs captures all files under src/tests/scripts, including future SVG/PNG/JSON/export inputs | Keep planned files under those roots; no build-input redesign or normal-build exporter is needed |
| Package probe | Existing dependency probe loads required assemblies without rendering Shell icons | Add actual staged-resource assertions and separate actual staged UI observation |
| Documentation validation | Publishing commit, tree and performed static checks are recorded on PR #13 | Documentation validation cannot establish any ICON runtime case |

The [map](../../ui/WF-ICON-01-ICON-MAP.md#4-source-candidates-and-twelve-icon-pilot) retains exact upstream paths and primary source references; the [specification](../../superpowers/specs/2026-12-11-wf-icon-01-ribbon-navigation.md#10-primary-technical-references) links the pinned control implementation. Reinspect the actual implementation delta rather than treating this planning baseline as permanently current.

## Impact plan for implementation

The planned delta adds neutral embedded PNGs, a finite UI image catalogue, assignments in existing Ribbon/tree construction and replacement/disposal behavior for theme/DPI changes. It preserves business services, permission predicates, package pins, command handlers and recovery guards. It does not add a live language switch, a new UI framework, runtime SVG/font parsing or a general command registry.

| Cases / affected subset | Required candidate work | Reuse boundary |
| --- | --- | --- |
| ICON-01/02; scoped WF-UI coverage | Reconcile actual commands/root/leaf union; independent stable map; real 8–12-icon pilot before full set; retained SVG/license/export provenance | Source availability, a mapping table or contact sheet is not actual control rendering |
| ICON-03; resource/package subset of WF-BASE-02/03 | Explicit neutral embedding, complete decoded images/dimensions/alpha, reviewed manifest/digests, hash-verified staged assembly inspection and actual deployed launch | Existing dependency probe and test-output assembly inspection cannot substitute for actual staged resources |
| ICON-04/05; WF-UI-01/04/05/06/10 subset | Current Medium icon-plus-text commands, separate binding load, conditional update, selected tree keys, permission filtering and dock/auto-hide/float/restore | Reuse unchanged command/permission fixtures with exact identities; no unrelated backend replay or fake authorized production nodes |
| ICON-06; WF-UI-02/03 and WF-BASE-08 subset | Actual palettes/state contrast, effective minimum window, available scale/monitor cases, logical nonstandard-DPI size/source selection and real English labels when implemented | A single DPI or neutral Vietnamese fallback cannot pass all monitor/language observations |
| ICON-07; editor/recovery and image-lifetime subset | Preserve pending values/control identity/close guards; test explicit image/list ownership and bounded replacement/disposal observations | Original guard evidence supplements but does not replace the new image-refresh interaction; working-set noise is not a lifetime proof |
| ICON-08; focused verification/provenance | One coherent final build/stage after pilot/corrections, focused positive-count tests and actual staged UI receipts | Preserve original tested SHA for reused pilot/prior evidence; documentation CI is not icon qualification |
| Designer and localization compatibility | Raw application-owned icons outside Form resources/satellites; combined language layout checks when real L10N is available | Requalify Designer Save only for an affected Designer-owned/shared-behavior delta; retain historical DES FAIL and separate L10N status |

The [WF-DESIGN record](WF-DESIGN-01.md), [WF-L10N record](WF-L10N-01.md) and historical WF-05 evidence retain their dispositions. ICON qualification can proceed on the declared current-language candidate; it does not require closing every unrelated platform/business gate. Any later language/resource/command delta has its own targeted combined-candidate checks.

## Original planning register

These are initial dispositions. The [specification](../../superpowers/specs/2026-12-11-wf-icon-01-ribbon-navigation.md#8-acceptance-matrix) defines the normative cases.

| Case | Required observation | Current result | Actual tested identity / raw evidence |
| --- | --- | --- | --- |
| ICON-01 | Complete semantic coverage and stable identity | NOT_VERIFIED | Baseline source map only; no integrated candidate execution |
| ICON-02 | Fluent Regular selection, representative trial and asset provenance | NOT_VERIFIED | Source paths/pin inspected; exporter, copied assets and actual Windows pilot pending |
| ICON-03 | Neutral embedded resources and packaged availability | NOT_VERIFIED | No compiled/staged icon resource execution |
| ICON-04 | Medium Ribbon integration and command preservation | NOT_VERIFIED | No icon-bearing actual Ribbon execution |
| ICON-05 | Navigation selection, permission and docking preservation | NOT_VERIFIED | No icon-bearing tree/permission/dock/float execution |
| ICON-06 | Theme, DPI and accessibility | NOT_VERIFIED | No actual rendered palette/DPI/monitor/English-layout receipt |
| ICON-07 | Editor state and image lifetime safety | NOT_VERIFIED | No new refresh/editor/lifetime execution |
| ICON-08 | Focused verification and evidence provenance | NOT_VERIFIED | No implementation build/test/staged-UI receipt |

## Required execution receipt

Record each case/sub-observation with its actual candidate/tested SHA, clean/dirty delta and patch digest; complete actual map and permission fixture; upstream revision/selected paths/source/license SHA-256; renderer version/binary or package digest and invocation; source optical size, target size/theme/alpha/padding policy; manifest/PNG/executable/package/build-input identities; package locks/toolchain; Windows/Framework/palette/DPI/monitor/UI language; command/interaction, exit/discovered/executed counts; screenshots/raw receipt links and archive digest. Include copy/output repeatability results and meaningful controlled missing-map/asset failures separately from the restored accepted candidate.

Retain pilot and final identities separately. Compiled/staged resource tests inspect bytes; actual GUI observations establish appearance and interaction. Read-only PackageProbe resource inspection must use the hash-verified staged bytes without accidentally unifying to the runner's referenced application. Record actual source-independent launch as its own observation. Source/asset/test corrections after final staging require a matching new stage and affected checks; never relabel a stale receipt.

Use synthetic local documents and existing hosted fixtures. If a disposable authorized backend supports a protected-screen observation, record that fixture/source pairing separately. Restore trial-owned UI preferences on a normal Windows account without deleting user configuration/business data. Keep unavailable DPI/monitor/language combinations explicit. English evidence requires implemented English resources; neutral icon culture independence is a separate assertion.

## Review and closeout boundary

The planning change is reviewed for source/mapping consistency, complete cross-links, matching ICON identifiers, encoding and a documentation-only diff. The current Client CI workflow runs Windows foundation and validate on planning PRs; its result validates the unchanged product and repository candidate, not the unimplemented icon feature.

Append implementation review, actual pilot/final Windows results, focused test counts, staged-resource/UI results, PR CI, Owner acceptance and any authorized merge/main CI only when each exists. Do not convert design approval, a pinned SVG path or documentation CI into ICON PASS. No whole-product gate, historical Designer failure, localization acceptance or release is closed by this planning commit.

## Implementation impact plan — 2026-12-12 (Asia/Bangkok)

Base e63485a3e9d8dfbd3c57821e7c4641dd116daa96 was clean and includes both accepted Designer and L10N changes. Use the existing checkout on codex/wf-icon-01. Actual inventory is 17 possible Ribbon slots including UiLanguage and optional UpdateCheck, seven roots and 39 leaves. UiLanguage shares the Language glyph.

The bounded delta covers ShellForm, NavigationPane, neutral asset embedding, developer export, shipped attribution and the resource/stage/hosted test surfaces. It requires an actual Windows 12-glyph pilot before the remaining eight exports, then a locked Release candidate, independent compiled and staged PNG checks, affected hosted regression, and a package UI launch. Compare palettes and actual available DPI and record separate limits for other monitor/platform settings. Exercise local catalogue working state and synthetic authorization fixtures. No earlier UI or packaging execution is reused as candidate evidence. Backend, Designer Save, first-flow and whole-product assertions retain their original receipts; none is counted toward this increment. CI and Owner acceptance are separate from local verification.

## Implementation verification — 2026-12-12 (Asia/Bangkok)

**IMPLEMENTED / LOCAL_VERIFIED (bounded Windows 11 scope).** Source baseline `e63485a3e9d8dfbd3c57821e7c4641dd116daa96` includes accepted WF-DESIGN-01 and WF-L10N-01. The implementation uses the existing checkout and a dedicated branch. The checks below use clean source `2ccf5cf72c0ef04477296d86db4f402e6d9ab35e`. Subsequent evidence and status edits are documentation-only. PR CI has a separate tested identity, and Owner acceptance remains open.

### 12-glyph Windows pilot before the full export

The first 12 glyphs ran at 96 DPI in actual Krypton controls at 900×580 in both palettes. The initial run used build `af09e92add9a49a19f08a8a0b3161f67` and test invocation `f66f258926a040d09f5af4ea93e4e8dc`. It exposed poor contrast from light glyphs on the SparkleBlue tree's pale canvas. The corrected build `38dc3a6497c24fc9bf57b9c13b96ca91` and test invocation `35fd21495d9744c886d94a61d6253a42` used dark Navigation ink on both palettes and light Ribbon ink on SparkleBlue. The corrected capture set records normal, disabled Save and selected/focused tree states. The 12-glyph tests each executed one assertion-bearing STA case. Both runs used the original base SHA with a dirty pilot delta and dedicated input fingerprints in their original receipts. Incremental outputs were reused during development; the original pilot executable and a standalone patch archive are unavailable. Later final-stage execution does not replace the pilot identity.

The remaining eight glyphs were exported after the corrected screenshots. The [manifest](../../../src/MyWHMS.WinForms/Resources/Icons/icons.manifest.json) identifies 20 pinned Fluent Regular SVGs, both notices, 63 semantic slots and 160 rendered PNGs. The direct resvg render preserves native-16 geometry and alpha at 16/20/24/32 pixels. The dark variant uses #f3f3f3 and the light variant uses the source ink #212121. All PNG digests matched repeat export via resvg-js 2.6.2 Windows x64 and Node v26.13.1. A disposable manifest with the final output digest altered returned a failure with all 160 pre-existing PNG digests unchanged. The original license, notice and each source SVG matched the recorded upstream Git blob and local SHA-256.

### Final Windows execution

| Identity | Recorded value |
| --- | --- |
| Windows / Framework | Windows 11 Home Single Language x64, 26H2 build 26300.10251; Framework release 534296, runner Framework 4.8.10011.0 |
| Toolchain | PowerShell 7.7.0, SDK 10.0.116, MSBuild 18.0.38.57010, compiler 5.0.0-2.26569.110 (70751fcf); Release, net48 x64, locked restore |
| Stage / build inputs | `930bc0bfafa845e78f9a5af1731f043c` / `3531abcdf229b9a64f188b6695bed0809638cfcc927c679940a1299207d2c21b` |
| Staged executable SHA-256 | `2f9b61e19baa6c7797b54c40fbc09d54d8243243b420253849fe8ba02a4aaf3d` |
| Test executable SHA-256 | `bca99a18af44ec74530adcef07e54b37adf48ef2a35586c45b3aa1144c3d3431` |
| Stage manifest SHA-256 / inventory | `07868c577ed66505ad5105e5a3000fdcb8a48a7296b882db978f4618c74a2312` / `c1fd692c31bec06fafb357e7fd88fe483bbdba7bff40a0023d87129b94f97a7f` |
| Icon manifest SHA-256 | `185d61bd7782b370db754c01000bf241b8f6e7e9e5eea26e0ea4bb8e1ae97bc9` |
| Export wrapper / render script SHA-256 | `7ac08bdb23c57508ad9a7878f47739ebb0b2c3f51c444fd80529eb14672bd502` / `ab092616f821b8f7627635559b0eec325ffe9ff36e6224cf2f91862eca3d4925` |
| App and test lock SHA-256 | `8ed420c9fb49e5c6a920144f70a1edfb9ed661948aeb7bdb2b3b84aa5a93cbc6` / `30610ad3f9f6a31564266d9586795eb6d5617bcaed86888c29038b1c57867dae` |
| Raw evidence archive | Local `artifacts/WFI01/WF-ICON-01-local-2ccf5cf.zip` / SHA-256 `a87d966a9fb801750db63de21a1d0f9239b1edaf62d4f3a098b344585dd80825` |

Build used `pwsh -NoProfile -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory artifacts/WFI01/f3/p`. Each method below used `scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method <filter>`. PackageProbe used the separate `-Suite PackageProbe -PackageDirectory artifacts/WFI01/f3/p` invocation, all with separate result roots under `artifacts/WFI01/f3`. Exit codes were zero, with **39 Unit and 10 PackageProbe cases executed**. No tests failed, skipped or went unrun. The stage test inspected the hash-verified executable bytes with `Assembly.Load(byte[])`. It decoded and validated all 160 images independently of the test runner's application assembly.

| Method / suite | Executed | Invocation |
| --- | ---: | --- |
| `MyWHMS.Client.Tests.Bootstrap.UiIconResourceTests.*` | 9 | `b071bc8d988842469082a3bbd0d1d889` |
| `MyWHMS.Client.Tests.Binding.ShellIconTests.*` | 3 | `0b6e93117bb046deac34d454c3a9c9c7` |
| `MyWHMS.Client.Tests.Binding.ShellTests.*` | 4 | `2db7b3ce4d44437e8fca102195958750` |
| `MyWHMS.Client.Tests.Binding.BindingLifecycleTests.*` | 13 | `afa1f502ae6549c898f71ef94e8821c6` |
| `MyWHMS.Client.Tests.Binding.UpdateWorkbenchTests.*` | 7 | `2dc5da0f97c14f6bad8136600e9b486d` |
| `MyWHMS.Client.Tests.Binding.UiLanguageSelectionTests.*` | 3 | `bf0623c85e354991b10f3aaff659e5e0` |
| `PackageProbe` | 10 | `4b9c3e01bc564583bab9548a17cf9985` |

Four staged launches from an empty temporary working directory outside the repository drew the Vietnamese Shell at 900×580, 96 DPI on one monitor, in Microsoft365Blue and SparkleBlue. Each process exited normally. After startup, the observed GDI process counts were 64, 64, 64 and 64. These independent launches are a bounded smoke observation. The raw receipt records each screenshot SHA-256 and verifies that the original layout bytes were restored. Hosted captures exercised genuine Vietnamese and English captions at minimum and maximized size. At 900×580 the Vietnamese Binding group may use the existing collapsed layout. Long protected Navigation captions can require horizontal scrolling or pane widening at the default width. Hosted authorized menus used a synthetic local HTTP fixture, including same-account denial of Product and Language and consequent removal of Translation.

| Case | Verified observations and limits |
| --- | --- |
| ICON-01 | PASS. 16 ordinary Ribbon slots plus conditional Update Check, seven roots and 39 leaves. Includes UI language and bound Binding Load. Both cultures resolve the same glyphs by stable ID. |
| ICON-02 | PASS within the recorded trial. Original source and notices, deterministic export, real 12-glyph pilot, then full map and asset checks. |
| ICON-03 | PASS. Neutral main-assembly PNGs and staged source-independent launch verified. English satellite has no icon family. Negative omission fixture rejected a missing Save resource. |
| ICON-04 | PASS in hosted/staged scope. Medium groups, text, disabled projection and bound Refresh glyph, update shortcut and close rules exercised. Hosted captures show both VI/EN layouts and the active Binding Ribbon action. |
| ICON-05 | PASS in hosted scope. Normal/selected keys, route identity with Enter dispatch, permission refresh and docked, hidden-to-shown and floating restore with live lists. Hardware-driven DPI reparenting remains NOT_VERIFIED. |
| ICON-06 | 96-DPI visual subset observed in both palettes. Actual 125/150/175/200% and mixed-monitor transitions remain NOT_VERIFIED. Pixel-size/source selection was tested through 225%, including invalid-size text fallback. Hover/pressed and accessibility beyond the recorded caption, focus and key observations remain NOT_VERIFIED. |
| ICON-07 | Hosted pending-cell, tab and unknown-outcome guard checks PASS. Per-owner bitmap disposal, repeated palette changes, docking restoration and staged restart smoke were exercised. Sustained vendor-renderer resource use and mixed-DPI lifetime remain NOT_VERIFIED. |
| ICON-08 | Local verified receipts and independent source review retained. CI evidence uses the separate PR execution identity. |

### Review and pinned renderer limitation

Independent read-only review of `958e71bf0a55e305f5b15f12e8fb8f72644480a7` identified three issues. The active Binding Load command now receives its own image projection over the existing ViewModel command, with palette and detach coverage. Export verification checks every digest before writing any PNG, proven by the disposable changed-digest fixture. The text-only fallback now supplies a nonempty unrecognized Navigation image key to suppress Krypton's default first image. Final checks were rerun on `2ccf5cf72c0ef04477296d86db4f402e6d9ab35e`.

Review of the exact Krypton Toolkit binary and its pinned source confirmed that the tree draws a temporary scaled bitmap into the ImageList-size rectangle. A paint graphics DPI different from 96 can incur two resampling passes. The renderer relies on collection/finalization for its per-paint temporary bitmap. Observed application-owned list and image lifetimes are bounded. Wider visual and resource qualification needs future observations and, if the limitation reproduces visibly, a compatible vendor correction with separate qualification. [Pinned renderer](https://github.com/Krypton-Suite/Standard-Toolkit/blob/0a92d7e9db4ee43a97b0321462f4c109c60f6cc7/Source/Krypton%20Components/Krypton.Toolkit/Controls%20Toolkit/KryptonTreeView.cs#L2188-L2242)

Windows 10, higher-DPI and mixed-monitor desktop qualification remain open. The historical WF-05 Designer failure and deferred F15-01 retain their original dispositions. Owner acceptance, merge and whole-product gates remain open.

## Closeout — 2026-12-12 (Asia/Bangkok)

**MERGED / OWNER_ACCEPTED / CLOSED (bounded Windows 11 / 96-DPI delivered scope).** The Owner approved the exact reviewed HEAD and closeout of the delivered scope on 2026-12-12. See [Owner acceptance](https://github.com/chung6a8m/MyWHMS.WinForms/pull/17#issuecomment-7644023958), [independent source review](https://github.com/chung6a8m/MyWHMS.WinForms/pull/17#pullrequestreview-6310313807) and [independent raw archive review / F17-01 closure](https://github.com/chung6a8m/MyWHMS.WinForms/pull/17#pullrequestreview-6310382497).

| Identity / evidence | Disposition |
| --- | --- |
| Approved PR HEAD | `95d78a3d166af68e18d521860c6777d3b3be1834` |
| PR Client CI | [run 48897792250 attempt 1](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48897792250), PR_CI_VERIFIED / PASS 2/2; locked Release net48 x64 build, Unit 266/266, PackageProbe 10/10 |
| Merged PR | [#17](https://github.com/chung6a8m/MyWHMS.WinForms/pull/17), merge commit `b03314d35d769008eab2a6ce7ef7eb9139d5b6c0`; comparison to reviewed HEAD has no changed files |
| Main CI at merge commit | [run 48928711569 attempt 1](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48928711569), MAIN_CI_VERIFIED / PASS 2/2; locked Release net48 x64 build, Unit 266/266, PackageProbe 10/10 at exact merge SHA |
| Final local product / build | `2ccf5cf72c0ef04477296d86db4f402e6d9ab35e`, clean, build `930bc0bfafa845e78f9a5af1731f043c`; original input/executable/package identities in implementation receipt above |
| Local test results | Unit 39/39 and PackageProbe 10/10; independently inspected all seven xUnit XMLs and JSON receipts; no failures, skips or not-run cases in the final seven invocations |
| Raw archive | `WF-ICON-01-local-2ccf5cf.zip` SHA-256 `a87d966a9fb801750db63de21a1d0f9239b1edaf62d4f3a098b344585dd80825`, 53 files, CRC clean; supplied directly by Owner for independent review, not committed to repository |
| F17-01 | CLOSED — independent archive evidence review within bounded scope |

The full delta from the clean final local product to the approved PR HEAD consists of eleven Markdown files; there are no product, asset, test or build-input changes. The merge retains the reviewed tree. Local results keep the original tested SHA and are not relabeled as execution on PR or main.

The independent review corroborated the 20 original SVG and 160 PNG digests against the build inventory, manifest coverage of 17 Ribbon slots, seven roots and 39 leaves, the staged package manifest hash, the hosted mapping/permission refresh, dock/restore, Binding command, pending-cell and close guard checks, and derived-image disposal checks. All 18 captures were examined: four corrected pilot, ten hosted bilingual and four staged Vietnamese. The four staged screenshot hashes matched the visual receipt; each process exited normally, startup GDI count was 64 each and layout was restored. This is startup smoke evidence, not a sustained renderer lifetime measurement.

The two dirty pilot inventories and successful one-case receipts support the recorded 12-glyph pilot followed by the complete export. The retained preflight failure `f4f27e34cfe64e678229ca78acc674c9` had runnerStarted=false and zero tests; it remains FAIL, not included in PASS totals. The initial pre-correction captures, pilot XML, original pilot executable and standalone dirty patch are unavailable. Correction chronology is receipt-based; only corrected pilot/final captures were independently observed. The archive lacks executable/package binaries, so executable hashes were corroborated across receipts rather than independently recomputed from binary bytes. The negative export log rejects a changed digest, and its result reports all 160 existing digests unchanged; individual before/after files are not included.

ICON-01..05 are accepted within their recorded resource, hosted and staged scopes. ICON-06 is accepted only for observed 96-DPI configurations; actual 125/150/175/200% and mixed-monitor transitions, Windows 10 and unobserved hover/pressed/accessibility assertions remain NOT_VERIFIED. ICON-07 hosted editor and application-owned disposal checks are accepted; sustained pinned Krypton renderer resource use and mixed-DPI lifetime remain NOT_VERIFIED. ICON-08 is accepted for the reviewed bounded evidence; separate CI dispositions remain as recorded above. Long labels may require pane widening/horizontal scrolling and the Vietnamese Binding group may collapse at minimum width. The original WF-05 Designer FAIL and deferred F15-01 ([issue #16](https://github.com/chung6a8m/MyWHMS.WinForms/issues/16)) retain their dispositions. No whole-product gate is closed, no release published and no new product change authorized. The closeout update is documentation-only; any CI triggered by that update is a separate execution identity.
