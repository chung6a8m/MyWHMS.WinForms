# WF-ICON-01 Ribbon and Navigation Icons Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Execution status (2026-12-12).** PR #17 is MERGED / OWNER_ACCEPTED / CLOSED (bounded Windows 11 / 96-DPI scope). F17-01 CLOSED. The [closeout](../../acceptance/evidence/WF-ICON-01.md#closeout--2026-12-12-asiabangkok) records exact evidence identities and limits. The original task checklist describes the full qualification matrix, not a claim that unobserved platform/state assertions passed.

**Goal:** Add recognizable Fluent Regular icons beside existing Ribbon and Navigation text, with complete stable mappings and qualified theme/DPI behavior, while preserving the compact layout, permissions and live editing state.

**Architecture:** Keep a curated, pinned SVG subset and reproducible development-only export. Embed committed transparent PNGs as neutral raw resources. A small UI-owned catalogue supplies borrowed bitmaps; Navigation owns its keyed ImageLists. Integrate through existing code-built controls and palette/DPI lifecycle without changing command architecture.

**Tech Stack:** .NET Framework 4.8 (`net48`), Windows x64, Krypton `110.26.11.334`, System.Drawing/Windows Forms, existing xunit.v3 STA and package harnesses. No runtime SVG renderer, icon font or new UI framework.

**Spec:** [Approved WF-ICON-01 and ICON-01..08](../specs/2026-12-11-wf-icon-01-ribbon-navigation.md#8-acceptance-matrix). Read the [icon map](../../ui/WF-ICON-01-ICON-MAP.md), [laptop procedure](../../acceptance/WF-ICON-01-LAPTOP.md), [evidence](../../acceptance/evidence/WF-ICON-01.md) and [testing policy](../../engineering/TESTING_CI_POLICY.md).

## Global Constraints

- The Owner selected option A and authorized these documents on PR #13 on 2026-12-11 (Asia/Bangkok). Design is OWNER_APPROVED; implementation is PLANNED and ICON-01..08 are NOT_VERIFIED. This planning commit delivers no product assets or runtime behavior.
- Reinspect the actual implementation base. The source review used main `b5a4226cd01991fd5f2f484ddba7c4b1cb78e601` and documentation parent `2af54e76944122e3d24c9f61350473f603fc7ebc`, which have identical product source. Current coverage is 16 possible Ribbon slots, seven roots and 39 potential leaves; permissions still determine what appears.
- Keep `net48`, x64, Krypton pins, MediatR `12.5.0`, SDK policy and package locks. The new renderer is a separately pinned development tool, selected during implementation before export; this plan does not claim an existing qualified renderer.
- Retain the current Medium Ribbon, captions, shortcuts, handlers, enabled-state/active-editor projection, route Tags and permission filters. Do not add large buttons, a generic command registry, new destinations or icons on unrelated tabs/grids/status surfaces.
- Use stable semantic IDs independently of captions and culture. Embed raw PNGs with explicit neutral manifest names outside Form Designer `.resx` and language satellites. UI image loading stays outside Program's BCL-only early diagnostics.
- Keep one bounded image catalogue owner and explicit ImageList ownership. Image-only refresh preserves navigation selection/expansion, controls, pending input and operation identity. Existing explicit theme/reset behavior remains authoritative, including ApplyTheme's current ExpandAll; this increment does not add a new expansion policy.
- Follow WF-DESIGN resource ownership without requiring an unrelated Designer Save trial for code-built controls and separate raw assets. Real English layout is qualified when WF-L10N-01 implementation exists. Preserve their evidence/status boundaries and the [recovery contract](../../engineering/RECOVERY_CONTRACT.md).
- Normal builds consume committed PNGs without invoking an exporter or downloading artwork. Keep SVG/manifest/PNG inputs under `src/` and export tooling under `scripts/`, which the current build-input receipt already covers. Preserve upstream bytes through narrow asset rules rather than changing repository-wide BOM/CRLF conventions.

## Review Focus

Check complete actual mappings rather than just non-null images; the separate binding-load and conditional update buttons are easy to miss. Keep Update distinct from Refresh. Inspect the exact compiled and staged neutral PNGs, not source filenames or an already-loaded same-identity application assembly. Distinguish a representative Windows trial from full-candidate acceptance, and source/API inspection from actual mixed-monitor rendering. Verify selected/disabled contrast, floating Navigation refresh, stream/bitmap ownership and pending-editor preservation.

## Baseline and file/interface map

All new code, assets and tests below are planned. Existing source links identify integration points, not completed icon support.

| File or bounded path | Planned responsibility |
| --- | --- |
| `src/MyWHMS.WinForms/Resources/Icons/Source/` | Selected original SVG bytes and upstream LICENSE/NOTICE provenance. |
| `src/MyWHMS.WinForms/Resources/Icons/Generated/` | Flat, committed transparent PNG outputs for finite theme/DPI variants. |
| `src/MyWHMS.WinForms/Resources/Icons/icons.manifest.json` | Stable IDs, source/export/output identities and complete selected resource inventory. |
| `scripts/icons/Export-UiIcons.ps1` and adjacent renderer pin/configuration | Explicit reproducible development export; no normal-build hook. |
| `.editorconfig` / `.gitattributes` | Narrow source-artwork byte-preservation rule only where needed. |
| [Application project](../../../src/MyWHMS.WinForms/MyWHMS.WinForms.csproj) | Explicit neutral PNG EmbeddedResource items and stable LogicalName values. |
| `src/MyWHMS.WinForms/Views/UiIcons.cs` | Finite semantic catalogue/cache with owned Bitmap lifetime; a small UiIconMap.cs may separate mapping if useful. |
| [ClientBootstrapper](../../../src/MyWHMS.WinForms/Bootstrap/ClientBootstrapper.cs) | Register one UI catalogue owner and arrange disposal after its borrowing controls. |
| [ShellForm](../../../src/MyWHMS.WinForms/Views/ShellForm.cs) | Assign ImageSmall through the Button helper and separate binding-load path; refresh surviving controls. |
| [NavigationPane](../../../src/MyWHMS.WinForms/Views/NavigationPane.cs) | Map roots/leaves in every population path; own keyed normal/selected ImageLists and refresh docked/floating instances. |
| [ClientTheme](../../../src/MyWHMS.WinForms/Views/ClientTheme.cs) | Retain the single palette owner; expose/reuse the existing light/dark choice without another global manager. |
| [Shipped notices](../../../src/MyWHMS.WinForms/THIRD-PARTY-NOTICES.txt) and [dependency notes](../../references/DEPENDENCY_NOTICES.md) | Add actual adopted artwork/exporter attribution when assets are introduced. |
| `tests/MyWHMS.Client.Tests/Bootstrap/UiIconResourceTests.cs` | Required map/manifest/compiled-image assertions and controlled omission checks. |
| `tests/MyWHMS.Client.Tests/Binding/ShellIconTests.cs` | Actual hosted STA Ribbon/tree/lifecycle/permission assertions. |
| [Existing ShellTests](../../../tests/MyWHMS.Client.Tests/Binding/ShellTests.cs) | Reuse affected workbench, layout, palette and editor-state fixtures. |
| [PackageProbeTests](../../../tests/MyWHMS.Client.Tests/Packaging/PackageProbeTests.cs) | Add read-only assertions over the actual hash-verified staged executable's PNG resources. |
| [Test project](../../../tests/MyWHMS.Client.Tests/MyWHMS.Client.Tests.csproj) | If needed, copy/embed the reviewed icon manifest as a controlled test fixture without source-cwd dependence. |
| Spec, map, laptop/evidence, roadmap, acceptance, UI design system and AGENTS.md | Reconcile final mapping/implementation and exact evidence without rewriting historical results. |

### Task 0: Reconcile the candidate and affected verification

**Files:** current ShellForm/NavigationPane, map, implementation evidence and existing test fixtures.

- [ ] **Step 1: Record the base and delta.** Capture source SHA, clean/dirty state, toolchain/pins and whether DESIGN/L10N changes are present. Read actual button construction, navigation population and permission predicates. Reconcile all 62 baseline slots and any real additions/removals; a future UI-language command is conditional, not a dummy entry.
- [ ] **Step 2: Fix the inventory contract.** Use the map's 20 semantic IconIds and explicit assetStem values. Current UpdateCheck uses Update/Arrow Download; data/trial reload uses Refresh/Arrow Sync. Route Tags remain the existing route strings and captions remain resources. The manifest must not derive identity from translated text or node order.
- [ ] **Step 3: Write the impact plan.** Select compiled-resource checks, actual hosted shell/navigation behavior, affected existing shell tests, staged-resource inspection and Windows visual/lifetime observations. Use controlled session/HTTP fixtures for permissions. Reuse unaffected prior evidence with its original tested identity and delta rationale; do not rerun unrelated business/platform gates merely because icons are added.
- [ ] **Step 4: Confirm boundaries.** Review current early startup, package inventory and build-input capture. Keep image decoding out of early arguments/probe failures. If a concrete Designer-owned delta is necessary, add its targeted Save/reopen check before final build; independent raw resources alone do not require it.

### Task 1: Prepare source provenance and the representative asset export

**Files:** Source, manifest, scripts/icons, narrow asset-format rules and actual notices.

- [ ] **Step 1: Vendor the selected pilot subset.** Start with the map's twelve proposed pilot glyphs, choosing 8–12 actual controls for the trial. Obtain files from official Fluent commit `e4d15eae757a9b04c9b22186c0b1806f7a7134cc`; verify exact paths and Git blob identities from the map, then record SHA-256 of copied bytes. Preserve original SVG and LICENSE/NOTICE bytes. Do not import the whole library.
- [ ] **Step 2: Preserve source identity.** Add a narrow Source SVG encoding/attribute rule so checkout/editing cannot normalize the upstream UTF-8/no-BOM/LF bytes through general BOM/CRLF rules. Preserve/license-hash other copied upstream files deliberately. Keep any render-time recoloring/sizing transformation in recorded export settings rather than silently editing the original.
- [ ] **Step 3: Select and pin the exporter.** Record renderer name, exact version and executable/package SHA-256, supported input/settings and actual invocation. Keep tooling under scripts/icons. Select a small reproducible development tool compatible with the existing developer workflow; no runtime dependency, ordinary-build network request or new UI library follows from that choice.
- [ ] **Step 4: Export the bounded pilot matrix.** Use native-16 Regular optical artwork rendered directly to 16/20/24/32 physical pixels for the same 16-logical-pixel slot. Use `light`/`dark` variants and transparent padding; a native-20 optical source or selected-foreground variant requires a recorded trial reason. Keep filenames `<assetStem>_<variant>_<physicalSize>.png`. Do not upscale a 16px raster, mix deprecated Color/Light styles or pre-apply Krypton's disabled washout.
- [ ] **Step 5: Prove export repeatability.** Record source optical size, target size/ink, alpha/color-profile/metadata policy, renderer/script identity and output hashes. Export again into an owned temporary directory with identical inputs and compare expected PNG hashes. Resolve nondeterministic metadata explicitly. Pilot output/provenance is partial coverage, not a full-set PASS.

### Task 2: Build the small catalogue and observe real pilot controls

**Files:** UiIcons, application resource items, minimal ShellForm/NavigationPane integration, ClientBootstrapper and relevant hosted fixture.

**Proposed interfaces:** Use a small `UiIconId` set and finite palette/state variants. A catalogue method such as `TryGet(UiIconId id, UiIconVariant variant, int physicalSize)` returns a borrowed cached Image or the defined text-only recovery result. Callers cannot dispose borrowed catalogue images. Navigation owns each constructed ImageList and any private image copies. Exact names may follow existing conventions; ownership and finite input semantics are mandatory.

- [ ] **Step 1: Embed raw neutral PNGs explicitly.** SDK defaults do not add arbitrary PNGs as resources. Use the following item shape with globally unique flat filenames; do not add UiIcons.resx or image keys to WorkbenchForm.resx:

```xml
<None Remove="Resources\Icons\Generated\*.png" />
<EmbeddedResource Include="Resources\Icons\Generated\*.png">
  <LogicalName>MyWHMS.WinForms.Resources.Icons.%(Filename)%(Extension)</LogicalName>
  <WithCulture>false</WithCulture>
</EmbeddedResource>
```

- [ ] **Step 2: Implement bounded loading/ownership.** Resolve exact resource names from `typeof(UiIcons).Assembly`. Decode the stream and clone to an owned Bitmap before disposing the stream. Cache only the finite selected outputs; never generate an arbitrary per-color/per-observed-DPI cache. Register one catalogue owner and dispose controls/lists before their borrowed images. Do not initialize this service from BCL-only diagnostics.
- [ ] **Step 3: Connect real pilot surfaces.** Assign ImageSmall to existing Medium Ribbon buttons, including the separately constructed binding-load button. Use a real keyed 32-bit ImageList for representative existing tree nodes, setting ImageSize before population and both ImageKey/SelectedImageKey. A hosted actual-control fixture can expose permitted nodes without adding fake production routes. Preserve command/permission behavior.
- [ ] **Step 4: Run the Windows pilot.** Build with `pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore`; record the receipt, actual executable/fixture and observed controls. Follow the laptop procedure for both palettes, small-size legibility, disabled/selected contrast, text spacing, effective minimum width and available DPI configurations. Capture actual controls, not only a contact sheet.
- [ ] **Step 5: Record corrections before expanding.** Resolve the pilot's weight, padding, ink and DPI issues, then record the selected disposition and candidate identity. Keep partial coverage explicitly partial. If the pinned controls reveal a material limitation, document its smallest correction and affected evidence; do not silently patch/upgrade Krypton or mark an unobserved monitor case PASS.

### Task 3: Complete the map and safe refresh lifecycle

**Files:** full source/output manifest, UiIcons/map, ShellForm, NavigationPane, ClientTheme and focused hosted tests.

- [ ] **Step 1: Finish the remaining artwork.** After pilot qualification, review/export the map's eight remaining glyphs using the qualified settings. Record every final asset/digest and any deliberate substitution. Complete all current mappings, including optional update and any actually implemented language selector. Every required key resolves to its reviewed semantic glyph; a generic fallback does not establish coverage.
- [ ] **Step 2: Finish Ribbon integration.** Assign the correct ImageSmall for every helper-created command and binding-load command. Keep current Medium minimum/maximum settings, labels, shortcuts, click handlers, enabled state and active-page command binding. A 32px bitmap at 200% still serves the small logical slot. Preserve updater eligibility/guards and use its controlled fixture instead of triggering a real application update.
- [ ] **Step 3: Finish all tree population paths.** Use the map for roots and leaves in Restore, PopulateMaster, PopulateSales and PopulateDocuments. Keep Tag routing and existing permission predicates; roots retain their non-action behavior. Set both normal/selected keys, using a selected-foreground variant only where contrast needs it. Ordinary item icons do not use StateImageList.
- [ ] **Step 4: Refresh by the actual owner.** Select the intended physical slot from the owning control's DPI using the spec's rounded `16 * DPI / 96` rule, preserving PerMonitorV2, the 96-DPI baseline and central font. Exact committed variants are borrowed; for intermediate/outside-inventory sizes, use the smallest adequate source or largest available source and at most one resize for the actual control when needed. Keep derived images owned by the active Ribbon/Navigation owner, not an arbitrary-DPI shared cache; release old references/images on replacement. Invalid or unsupported control sizes use safe text-only recovery with an explicit qualification limit. Verify no second control scaling. Build a fully populated replacement list for new size/depth/theme, attach safely and dispose the prior owned list. Refresh a docked, auto-hidden or floating Navigation through its owner, not only ShellForm.Controls traversal. Keep image-only refresh separate from existing explicit ApplyTheme/Reset expansion semantics.
- [ ] **Step 5: Preserve working state and lifetime.** Update image references in surviving controls without recreating tabs/editors, committing pending cell text or changing command ownership. Unsubscribe/release on replacement, restore and final disposal. Keep catalogue reuse bounded; controls borrow images and do not dispose another view's image. The runtime can retain the caption if a cosmetic image unexpectedly fails; required-map/resource tests must still reject missing assets.
- [ ] **Step 6: Add meaningful hosted assertions.** In ShellIconTests use existing STA/session fixtures to inspect actual buttons/tree keys, selected/unfocused nodes, authorized/absent nodes, handler/keyboard behavior and replacement paths. Exercise pending edits, close Cancel, existing in-flight/uncertain ownership and repeated refresh/restore/disposal. Assert real state/control identity, not a second copy of the production lookup table. Include independent size/source-selection examples at 100/125/150/175/200/225% (175% => 28px from 32px; 225% => 36px from 32px when supported), invalid-size recovery, and repeated nonstandard-size transitions proving derived ownership stays bounded and exact variants remain available. Logical checks do not imply that those scales were observed on actual hardware. Record actual lifetime assertions plus bounded Windows transition/resource observations; working-set noise alone is not leak evidence.

### Task 4: Verify compiled resources and the actual deployed candidate

**Files:** UiIconResourceTests, ShellIconTests, affected ShellTests, PackageProbeTests and test manifest fixture metadata if needed.

- [ ] **Step 1: Assert the compiled resource contract.** Reconcile actual registered commands and route-definition union against the reviewed manifest. Require unique mappings/stems/names, exactly present required variants and valid source/output identity. Inspect PNG signatures, decoded dimensions, transparency and nonempty visible content; check culture-neutral names. Compare selected/unselected tree keys to real assets and prove lookup independent of vi-VN/en-US with test culture restored afterward.
- [ ] **Step 2: Demonstrate a meaningful negative control.** A bounded test fixture missing a required map entry/image must fail the corresponding completeness assertion. A disposable source/output mutation followed by an actual build can validate embedding omissions when needed. Keep controlled failure receipts separate and restore/finalize before staging. Never mutate the accepted stage or accept text-only/generic fallback as full coverage.
- [ ] **Step 3: Inspect the actual staged bytes.** Extend PackageProbeTests after its existing path/inventory/hash preflight. Read the staged executable bytes, verify their SHA-256 against the stage identity, then use `Assembly.Load(byte[])` or an equivalently isolated inspection to enumerate/decode its manifest PNGs without invoking application types. Do not use Assembly.LoadFrom here: same-identity unification can inspect the test-output app instead. The expected manifest fixture must not depend on the current source checkout directory.
- [ ] **Step 4: Preserve existing diagnostics/package behavior.** Keep dependency/startup/no-window/incomplete-package checks. No new product probe command, loose image deployment directory, updater layout or early UI dependency is needed. Existing stage/archive executable hashes cover embedded bytes. Current dependency-probe success alone does not establish image decoding or actual Shell rendering.
- [ ] **Step 5: Freeze source and create one final stage.** Finalize all map/assets/resource/test changes, and any affected Designer Save result, before the locked build below. Use a new empty package path and keep results outside it. Each command must exit successfully with positive execution counts and no failures/skips/not-run cases; zero discovery or stale-input refusal is not PASS.

```powershell
$iconTrialId = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$iconEvidence = "artifacts/WFI01/$iconTrialId"
$iconPackage = "artifacts/WFI01/pkg-$iconTrialId"
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory $iconPackage
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Bootstrap.UiIconResourceTests.*' -ResultsDirectory "$iconEvidence/res"
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.ShellIconTests.*' -ResultsDirectory "$iconEvidence/icons"
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.ShellTests.*' -ResultsDirectory "$iconEvidence/shell"
pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory $iconPackage -ResultsDirectory "$iconEvidence/package"
```

- [ ] **Step 6: Observe the actual staged UI.** Launch the stage from an unrelated working directory without depending on source assets/exporter/fonts/network. Follow the laptop procedure for complete Ribbon/tree coverage, both palettes, selected/disabled states, effective minimum size, available 100/125/150/200% scales and separate mixed-monitor transitions. Exercise dock/auto-hide/float, pending edits and bounded replacement/disposal observations. Record unavailable configurations honestly.
- [ ] **Step 7: Qualify the combined language candidate when available.** Neutral asset resolution can pass before localization. Genuine English caption width/layout requires implemented WF-L10N resources and an actual English run; culture fallback is not English evidence. Reconcile any new language command. Preserve original pilot identities and identify unaffected evidence reused; any final source/asset delta requires a matching build/stage and affected checks again.

### Task 5: Review, document results and retain remaining limits

**Files:** evidence, icon map, laptop procedure, acceptance, roadmap, design system, dependency notes and AGENTS.md.

- [ ] **Step 1: Assemble case-level evidence.** Record ICON-01..08 observations and exact source/dirty delta, asset/export/manifest/executable/package/input identities, toolchain, Windows/palette/DPI/language, commands/counts and raw screenshots/receipts. Distinguish pilot/final, hosted/manual, source-reviewed/executed and original/reused evidence. Do not replace an unobserved subset with a blanket PASS.
- [ ] **Step 2: Review the coherent delta.** Inspect product changes, asset/license provenance, mapping coverage and focused evidence together. Resolve findings with the smallest affected check set. Confirm original command/permission and recovery behavior; no historical DESIGN/L10N/WF-05 result is rewritten by this increment.
- [ ] **Step 3: Update delivery status to what exists.** Keep current documents PLANNED until implementation and corresponding evidence exist. Later record PR CI, Owner acceptance and any authorized merge/main CI separately. A successful planning-PR CI run validates unchanged product/repository gates, not the planned icon feature; publication remains a separate action.

## Rollback and limits

The future icon implementation is a UI/resource delta with no business migration. If an asset/UI regression appears, revert the coherent icon code/resource change through normal repository practice, preserving recorded provenance and findings. Do not roll back unrelated Designer/language work or delete user layout/data to conceal a failure. Unexpected runtime text-only recovery keeps the existing action recognizable but never closes missing-resource acceptance. Unavailable Windows/DPI/language observations retain their explicit status under the testing policy.
