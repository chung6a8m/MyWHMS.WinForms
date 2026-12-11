# WF-ICON-01 — Ribbon and Navigation icons

Date: 2026-12-11 (Asia/Bangkok). Design: **OWNER_APPROVED** through the Owner's selection of option A and request to add the necessary documents to PR #13. Implementation: **PLANNED**. ICON-01..08: **NOT_VERIFIED**. This documentation does not add image assets, change controls or establish Windows rendering results.

Source review baseline: `b5a4226cd01991fd5f2f484ddba7c4b1cb78e601`; documentation parent: `2af54e76944122e3d24c9f61350473f603fc7ebc`, with identical product source. Read the [implementation plan](../plans/2026-12-11-wf-icon-01-ribbon-navigation.md), [icon map](../../ui/WF-ICON-01-ICON-MAP.md), [laptop procedure](../../acceptance/WF-ICON-01-LAPTOP.md), [evidence record](../../acceptance/evidence/WF-ICON-01.md), [testing policy](../../engineering/TESTING_CI_POLICY.md) and [UI design system](../../ui/UI_DESIGN_SYSTEM.md).

## 1. Outcome and scope

Use **Microsoft Fluent System Icons Regular** to make existing Ribbon commands and Navigation entries easier to recognize while retaining their text. Keep the current compact **Medium Ribbon** arrangement. Its icon occupies a 16-logical-pixel slot; the approved pixel targets are 16, 20, 24 and 32 at 100%, 125%, 150% and 200% display scale.

Cover every current Ribbon command, the seven Navigation roots and every leaf that the existing permission rules allow. Use a shared stable identity map and neutral, theme-aware artwork. The same command or destination retains the same semantic icon when its caption is translated.

Deliver pre-rendered transparent PNGs embedded in the application, with the curated SVG source subset and reproducible export provenance retained in the repository. Preserve `net48`, Windows x64, Krypton `110.26.11.334`, existing package locks, command routing, permissions, editor state, keyboard behavior and docking.

Large Ribbon buttons, new Ribbon groups, document-tab/grid/status icon expansion, arbitrary user icon packs, runtime SVG/font rendering and a general command framework are outside this first increment. Backend behavior and release publication remain unchanged. WF-ICON-01 has its own implementation and acceptance scope even though its planning documents share PR #13 with the other approved follow-ups.

## 2. Reviewed current surfaces

`ShellForm` constructs buttons in a local `Button(...)` helper, explicitly assigning null to both image properties. `bindingLoad` is constructed separately. Groups have Medium minimum/maximum size and buttons have a Medium maximum. `NavigationPane` constructs a `KryptonTreeView` and ordinary `TreeNode` objects without an ImageList. Its leaf `Tag` values route actions; `ShellForm.UpdateSessionStatus()` supplies the authorized page keys.

| Surface at the source baseline | Count | Coverage boundary |
| --- | --- | --- |
| Ribbon commands | 15, plus optional UpdateCheck | Six ordinary groups and one conditional update group; include the separately constructed binding-load command. |
| Navigation roots | 7 | Catalogue, purchasing masters, purchasing, sales, warehouse, support and administration. |
| Catalogue leaves | 3 | Existing local document/master/new entries. |
| Purchasing-master leaves | 12 | Existing master definitions filtered by CanList. |
| Purchasing leaves | 3 maximum | Orders, receipts and inventory. |
| Sales leaves | 6 maximum | Two document lists and four customer master definitions. |
| Warehouse leaves | 5 maximum | Four workflows and attachments. |
| Support leaves | 2 maximum | Personal profile and Todo. |
| Administration leaves | 8 maximum | Three masters, three assignments and two server-localization entries. |

The 39 potential leaves do not all appear for every account. Keep the existing authorization result; adding an icon cannot make a hidden destination visible or actionable. These counts describe the reviewed baseline, not a permanent limit: reconcile the actual candidate with the [icon map](../../ui/WF-ICON-01-ICON-MAP.md), including a UI-language command only if WF-L10N-01 has actually introduced it.

The concrete integration points are `Views/ShellForm.cs`, `Views/NavigationPane.cs` and the existing centralized `Views/ClientTheme.cs` palette selection. The image catalogue is a small new `Views/UiIcons.cs`; keep mapping and ownership local to this feature. Split out a small map file only if it improves the reviewed implementation without changing command architecture.

## 3. Visual choice and representative trial

Regular is the baseline style on both Ribbon and Navigation. Use restrained neutral ink chosen for the actual light and dark palettes. Keep a consistent visual weight, optical size, transparent canvas and padding. The icon supplements the visible label; do not replace understandable commands with pictograms alone or encode permission/operation state only through color.

For a selected Navigation item, use the same Regular semantic icon with the existing selection highlight. The baseline uses light/dark neutral variants; add a selected-foreground variant only if actual contrast requires it, retaining the same semantic glyph. A Filled variant is optional only when a matching upstream Regular/Filled pair provides a concrete, reviewed benefit. Record that exception and its selected/unselected contrast checks; Filled coverage is not required for the baseline.

Before completing the full map, render **8–12 representative real icons** in the actual pinned Krypton controls on Windows. The map proposes New, Save, Close, ThemeLight, ThemeDark, Navigation, Refresh, Stock, Receipt, Shipment, Account and Settings. Select an 8–12-item trial that exercises action, document, inventory, identity and settings meanings, including both Ribbon and tree nodes.

Observe normal, disabled and selected/unfocused states in both supported palettes and the available display scales. Require recognizable 16-logical-pixel artwork, useful text spacing and no clipped or unreachable actions. A contact sheet or design mockup can support this review but does not establish actual control rendering. Use an authorized hosted fixture for otherwise hidden destinations; do not add fake production navigation entries to make a screenshot.

Record the exact source assets, export inputs, candidate identity, screenshots and chosen corrections. Complete the full mapping only after this representative trial supports the selected weight, padding, palette and DPI strategy. The trial is engineering qualification of the Owner-approved family, not a new blanket product approval or a full-coverage PASS.

## 4. Asset provenance, export and embedded ownership

| Planned path | Responsibility |
| --- | --- |
| `src/MyWHMS.WinForms/Resources/Icons/Source/` | Only the selected upstream SVG subset, retained with immutable source identity and license attribution. |
| `src/MyWHMS.WinForms/Resources/Icons/Generated/` | Committed transparent PNG variants used by the application. |
| `src/MyWHMS.WinForms/Resources/Icons/icons.manifest.json` | Semantic IDs, source paths/digests, upstream identity, target dimensions/theme ink and export provenance. |
| `scripts/icons/Export-UiIcons.ps1` | Explicit developer export operation using a pinned renderer and recorded settings. |
| `src/MyWHMS.WinForms/Views/UiIcons.cs` | Small stable-map/image catalogue, reusable bitmap cache and explicit lifetime ownership. |
| Application project resource items | Explicit PNG EmbeddedResource inclusion with stable logical names and WithCulture=false. |

Use the official [Fluent System Icons repository](https://github.com/microsoft/fluentui-system-icons) and retain its applicable [MIT license](https://github.com/microsoft/fluentui-system-icons/blob/main/LICENSE) and NOTICE unchanged with the selected asset provenance, with attribution in the existing shipped-notice process. The [icon map](../../ui/WF-ICON-01-ICON-MAP.md) records a concrete immutable upstream candidate; verify each selected SVG at that identity. A source pin establishes provenance, not rendering acceptance.

Record the upstream commit/release identity, exact selected file paths and content hashes. Render the selected 16-logical-pixel source artwork at the four physical targets. A native 20-size upstream drawing is an optional reviewed optical alternative, not an automatic substitution whenever the monitor is at 125%. For each output record the source optical variant, physical dimensions, neutral ink/theme, transparency/padding policy and output digest. Pin the renderer/tool version and binary or package identity, record the actual command/settings, and make export repeatable without unrecorded network inputs. Preserve the original source/license bytes and identity when a controlled recoloring or sizing transform is applied. Use narrowly scoped asset encoding rules where needed to keep upstream SVG/license bytes unchanged; do not normalize them through the general project BOM/CRLF convention or alter unrelated formats.

Normal restore/build consumes the committed PNGs. It does not download an icon library, invoke the exporter, load an SVG parser or require an installed icon font. The exporter is a development operation with its own reproducibility evidence. Do not import the entire upstream repository or add another Krypton package to obtain icons.

Keep generated filenames flat: `Generated/<assetStem>_<variant>_<16|20|24|32>.png`. Embed them through explicit `EmbeddedResource Include` items under `Resources/Icons/Generated`, with `LogicalName` equal to `MyWHMS.WinForms.Resources.Icons.%(Filename)%(Extension)` and `WithCulture=false`; `Update` alone would not add raw PNGs to the resource set. They are application-owned neutral assets, separate from Form Designer resources and translated string satellites. Source SVGs and the export manifest remain development/provenance inputs; runtime lookup uses the compiled assembly and never a loose source-tree path or working-directory-dependent filename.

Load an embedded image stream and clone the bitmap before closing that stream so the cached image has an independent lifetime. Do not reuse a caption ResourceManager, put application icon keys into `WorkbenchForm.resx`, or make early argument/probe diagnostics initialize the icon catalogue or UI. Verify emitted manifest names, decodable PNG content, correct dimensions/alpha and complete required mappings against the compiled candidate. An unexpected missing cosmetic image may retain the existing caption as text-only at runtime, without inventing a different icon or opening a modal error; every required mapping/image still fails qualification when absent. Neither text-only recovery nor a generic fallback icon establishes coverage.

## 5. Ribbon and Navigation integration

### Ribbon

Assign the selected small image in the existing Button helper and the separate binding-load construction. Preserve text, click handlers, shortcuts, enabled conditions and the active-editor command projection. Current Medium buttons consume ImageSmall; all four physical output sizes represent the same 16-logical-pixel slot. A 32-pixel high-DPI bitmap does not request a large-button layout.

Keep the existing groups and Medium size policy. Review minimum-width behavior after the image/text spacing is added, including optional UpdateCheck. No icon loader may issue a business action or change eligibility while images are refreshed.

### Navigation

Use a keyed ImageList with explicit 32-bit color and the intended physical ImageSize, configured before images are added. Apply both ImageKey and SelectedImageKey when constructing every covered root/leaf. Keep semantic icon IDs distinct from translated captions and from the route Tag; preserve existing mouse/Enter routing and authorization filtering.

Use the same image map in Restore, PopulateMaster, PopulateSales and PopulateDocuments so a session/permission refresh cannot create unillustrated replacement nodes. Group roots retain their existing non-action behavior. Do not use StateImageList for these ordinary node images or reinterpret checkbox/status semantics.

Changing an ImageList size/depth after its handle is created can recreate the handle and discard images. Build a fully populated replacement from original assets for a new DPI/theme when needed, attach it safely, and dispose the previous owned list after it is no longer referenced. Keep selected-node meaning, text, routing and existing expansion behavior intact. Image-only refresh must not rebuild the Shell or document pages; the existing explicit layout-reset operation retains its own behavior.

## 6. Theme, DPI, accessibility and image lifetime

ClientTheme remains the single palette owner: the current light/dark choices are Microsoft365Blue and SparkleBlue. Choose neutral image variants that work on their actual normal, hovered/pressed, disabled, selected and selected-without-focus surfaces. The pinned Ribbon renderer draws the supplied image and applies its disabled-state washout; it does not automatically recolor arbitrary artwork for a new theme. Supply the normal artwork to that path rather than pre-washing a disabled bitmap and transforming it twice.

Use the actual owning control/monitor DPI for pixel selection. Keep the application-level PerMonitorV2 opt-in, 96-DPI design baseline and central 10.5pt font. The image dimensions are derived afresh from the original assets, not repeatedly enlarged from an already scaled bitmap. The four committed raster sizes are an asset inventory, not an exhaustive list of possible Windows DPI values. For the actual intended physical slot, round `16 * owningDpi / 96` to the nearest positive pixel (midpoints upward). Reuse the exact-size variant when present; otherwise select the smallest committed size at least as large as the target, or the largest committed size if none is large enough (for example, 175% needs 28px from the 32px source). If the pinned control does not already perform the required sizing, resample once from that source into an owner-scoped image at the intended size, never from a previously resampled bitmap. Keep only current bounded owner variants; detach references and dispose replaced derived images. Do not add arbitrary DPI keys to the shared catalogue. Avoid double scaling by observing the actual control behavior. For invalid DPI or a size outside the supported control range, retain text-only recovery rather than allocating an invalid image; record the unqualified condition. Nonstandard scale behavior is tested logically; actual visual PASS remains limited to observed monitor configurations. Do not multiply control geometry or font sizes again because the images changed. Qualify 100/125/150/200% where available, and record actual monitor-transition evidence separately.

Navigation may be docked, auto-hidden or floating on another monitor. Update it through its owner rather than assuming it remains a descendant of ShellForm.Controls. Refresh images in the surviving controls when changing the palette or monitor, preserving docking mode and editor instances. Do not patch the vendor renderer or upgrade the pinned packages to conceal an observed limit; record the concrete issue and smallest proposed correction.

Give the cached bitmaps and each ImageList one explicit owner. Treat control image properties as references with a defined lifetime. Release replaced lists/images and event subscriptions on theme/DPI replacement, Navigation restore and final disposal, without disposing a bitmap still used elsewhere or leaving an unbounded cache for each observed DPI. Repeated transitions must remain usable without disposed-image exceptions or accumulating owned image resources.

Keep Ribbon/tree text and existing keyboard access. Verify icon/text spacing, meaningful accessible captions, focus/selection visibility and readability at the current 900×580 minimum window, ordinary size and available display configurations. If the screen constrains the actual minimum, record the effective size rather than claiming an unobserved 900×580 result. English-layout checks are required when implemented WF-L10N-01 resources supply genuine English captions; setting CurrentUICulture on the current neutral-only source does not establish English UI.

Icon refresh cannot save, normalize, discard or serialize pending editor input. Preserve open tab/control identity, selection, partially typed values and original in-flight/uncertain command ownership. Existing close/update guards remain authoritative under the [recovery contract](../../engineering/RECOVERY_CONTRACT.md).

## 7. Compatibility with the other follow-ups

[WF-DESIGN-01](2026-12-11-wf-design-01-designer-resources.md) defines the application-versus-Designer ownership rule. This increment follows it by embedding neutral PNGs separately. The current Shell and Navigation are constructed in code; a change limited to these controls and independent assets does not require an unrelated new Designer Save ceremony. If implementation changes a Designer-owned Form/resource or shared Designer behavior, revise the impact plan and perform the affected Save/reopen qualification before recording the final build. Preserve the historical Designer FAIL and its independent remediation status.

[WF-L10N-01](2026-12-11-wf-l10n-01-client-languages.md) changes captions and adds a local language selector in its own scope. Icons use stable application/semantic IDs and neutral resource names, so translation never changes their identity. Test culture-independent asset resolution without treating Vietnamese fallback as English runtime evidence. Reconcile new commands only when present in the actual candidate.

These are separately traceable scopes on one planning PR. Carry forward applicable resource/UI risks and actual prerequisite evidence; do not block a bounded icon review on every historical open platform/business gate or relabel those gates as closed by the icon work.

## 8. Acceptance matrix

All new cases start **NOT_VERIFIED**. Design approval, a source mapping and a successful export are separate from compiled-resource, Windows rendering and interaction evidence.

| Case | Label | Observable acceptance |
| --- | --- | --- |
| ICON-01 | Complete semantic coverage and stable identity | The actual Ribbon and all seven Navigation roots/authorized leaves have reviewed semantic mappings independent of captions and route tags; conditional/new commands are reconciled explicitly. |
| ICON-02 | Fluent Regular selection, representative trial and asset provenance | An actual 8–12-icon Krypton trial supports Regular artwork, sizing and palette choices before full coverage; the curated SVG/license/source pin and reproducible PNG export are recorded. |
| ICON-03 | Neutral embedded resources and packaged availability | Every required PNG is decodable at its declared size/alpha, resolves by a stable neutral manifest name and is available from the deployed assembly without loose files, network or runtime SVG/font dependencies. |
| ICON-04 | Medium Ribbon integration and command preservation | Small icon plus text remains within the current Medium arrangement; commands, shortcuts, enabled states and active-editor dispatch retain their behavior, including binding load and optional update. |
| ICON-05 | Navigation selection, permission and docking preservation | Root/leaf icons remain correct when selected, refreshed, docked, auto-hidden, floating or restored; mouse/Enter routes and permission filtering are unchanged. |
| ICON-06 | Theme, DPI and accessibility | Icons/text remain recognizable in recorded palette/state/DPI combinations and at the effective minimum size, with usable focus/accessibility; English and mixed-monitor claims match actual available implementations/environments. |
| ICON-07 | Editor state and image lifetime safety | Image refresh preserves pending edits and command ownership; repeated replacement/restore/disposal releases owned image resources without stale references, unbounded growth or bypassed close guards. |
| ICON-08 | Focused verification and evidence provenance | Locked build, relevant focused tests and actual staged UI checks are tied to exact inputs; pilot/final, automated/GUI and PR/main/Owner evidence remain distinct with explicit limits. |

## 9. Focused verification and evidence

Create `MyWHMS.Client.Tests.Bootstrap.UiIconResourceTests` for the compiled mapping/resource contract and `MyWHMS.Client.Tests.Binding.ShellIconTests` for actual hosted Ribbon/Navigation behavior. Reuse existing `Binding.ShellTests` for affected workbench, palette, layout and editor assertions. Use existing STA fixture conventions and restore culture/global state changed by a test. Permission scenarios use existing controlled session/HTTP fixtures; the icon-only delta does not justify rerunning the full backend suite.

Required-map/asset omissions must fail meaningful coverage assertions instead of being accepted through a generic image or zero discovery. Prove size, nonempty visible content, transparency and selected/unselected key resolution on the compiled output; source filenames alone are insufficient. For image ownership, combine focused lifetime assertions with a bounded repeatable Windows transition observation; a single working-set reading is not proof of leak freedom.

Use one final locked build and fresh stage after the pilot, complete mapping, export and any source corrections. Run the focused tests and extend `Packaging/PackageProbeTests.cs` with read-only assertions over the actual staged neutral PNG resources. After the existing package/hash preflight, read that executable's verified bytes and use `Assembly.Load(byte[])` to inspect its manifest streams without invoking product types; `Assembly.LoadFrom` could unify the same assembly identity with the test runner's referenced application and accidentally inspect the wrong copy. Verify required names, decoded images and asset identities against the reviewed manifest.

PackageProbe retains its startup/dependency/no-window checks; resource inspection does not render the Shell and cannot alone prove icons look correct. Launch and inspect the actual staged client from an unrelated working directory, with asset/source directories unavailable as a runtime dependency. No harness mutation of the accepted stage or operator preferences is needed.

Record source SHA/dirty delta, input/build identity, executable and asset-manifest digests, upstream/export identities, environment/palette/DPI, commands/counts, raw receipt links and exact observed limitations. The [laptop procedure](../../acceptance/WF-ICON-01-LAPTOP.md) defines the pilot-to-final ordering. Source/asset changes after the final build require a new matching stage and affected checks, not a renamed prior receipt.

Configured CI currently executes the Windows foundation workflow even for documentation-only PRs. Such a run checks the unchanged product and current repository gates; it cannot qualify the planned icon feature. Owner acceptance, merge/main CI and release publication retain their separate authorization/evidence. No whole-product gate closes from ICON-01..08 alone.

## 10. Primary technical references

- [Pinned Ribbon image selection and logical draw sizes](https://github.com/Krypton-Suite/Standard-Toolkit/blob/0a92d7e9db4ee43a97b0321462f4c109c60f6cc7/Source/Krypton%20Components/Krypton.Ribbon/View%20Draw/ViewDrawRibbonGroupButtonImage.cs).
- [Pinned Ribbon image rendering and disabled-state transformation](https://github.com/Krypton-Suite/Standard-Toolkit/blob/0a92d7e9db4ee43a97b0321462f4c109c60f6cc7/Source/Krypton%20Components/Krypton.Ribbon/View%20Draw/ViewDrawRibbonGroupImageBase.cs).
- [Pinned KryptonTreeView ImageList and selected/unselected rendering](https://github.com/Krypton-Suite/Standard-Toolkit/blob/0a92d7e9db4ee43a97b0321462f4c109c60f6cc7/Source/Krypton%20Components/Krypton.Toolkit/Controls%20Toolkit/KryptonTreeView.cs).
- [Microsoft ImageList size and handle-lifetime guidance](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.imagelist.imagesize) and [ImageList defaults/ownership](https://learn.microsoft.com/en-us/dotnet/api/system.windows.forms.imagelist.-ctor).

The [toolchain record](../../engineering/WF-00-TOOLCHAIN.md) explains the pinned Toolkit/Ribbon source identity. References establish API behavior; the actual Windows candidate still needs its own rendering and lifetime evidence.
