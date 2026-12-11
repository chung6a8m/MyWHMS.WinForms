# WF-ICON-01 design approval, impact and evidence

Recorded: 2026-12-11 (Asia/Bangkok). Increment: **WF-ICON-01 — Ribbon and Navigation icons**.

**Current disposition:** option A selected and design approved; documentation is added to the existing [PR #13](https://github.com/chung6a8m/MyWHMS.WinForms/pull/13) at the Owner's request. Product implementation is **PLANNED**. ICON-01..08 executions are **NOT_VERIFIED**. No artwork export, product icon integration or actual Windows rendering result is claimed by this planning work.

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

## Candidate execution register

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
