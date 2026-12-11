# WF-ICON-01 laptop qualification — Ribbon and Navigation icons

Status: **PLANNED / NOT_VERIFIED**. Execute only after the corresponding implementation exists. Read the [specification](../superpowers/specs/2026-12-11-wf-icon-01-ribbon-navigation.md), [plan](../superpowers/plans/2026-12-11-wf-icon-01-ribbon-navigation.md) and [icon map](../ui/WF-ICON-01-ICON-MAP.md). Record results in [WF-ICON-01 evidence](evidence/WF-ICON-01.md). This documentation has not rendered the proposed icons in the client.

## 1. Candidate and environment

Record the implementation candidate SHA, clean/dirty status and impact plan. Identify the actual command/node inventory and whether WF-DESIGN-01 or WF-L10N-01 implementation is included. The current planning baseline has neither feature implemented; preserve their original statuses and evidence. A new icon/language command appears in scope only when it actually exists in the candidate.

Record Windows edition/build, x64, Framework release/runtime, actual SDK/MSBuild/compiler, package-lock identities, palette identifiers, display scale, monitor arrangement and UI culture. Use the repository's pinned toolchain and current wrappers. A build/source scan does not establish desktop rendering. The future `UiIconResourceTests` and `ShellIconTests` classes named below must exist; zero discovery is a failure.

Prefer a disposable Windows account for interactive work. If the normal account is used, preserve the existing UI layout/theme and, if applicable, language preference before the trial, and restore only those owned values afterward. Do not remove the user-data directory, configuration, logs or business data. Record the ordinary/maximum window sizes actually available, including whether 900×580 can be observed on the selected screen.

Use the local catalogue for unsaved edits and existing hosted Windows session fixtures for authorized/denied Navigation entries and in-flight/uncertain editor conditions. A disposable authorized backend may support an actual protected-screen observation when needed; record it separately. Do not make a production mutation or rerun the whole backend suite to qualify icons.

## 2. Representative trial before full coverage

Choose 8–12 actual assets from the map's proposed New, Save, Close, ThemeLight, ThemeDark, Navigation, Refresh, Stock, Receipt, Shipment, Account and Settings set. Include real Ribbon buttons and Navigation roots/leaves. Confirm the selected upstream SVGs at the recorded immutable source identity and retain their license notice. Record the exact chosen files and hashes.

Before export, record the implemented `scripts/icons/Export-UiIcons.ps1` invocation, pinned renderer version/binary or package digest, source optical variants, theme ink, dimensions, alpha/padding policy and output location. The export script and manifest are planned files in this dossier; do not substitute an invented command or claim they already ran. Render the selected 16-logical-pixel artwork into 16/20/24/32-pixel PNG variants; a native 20-size source is a separately reviewed optical option. Repeat the same export into an owned temporary output and compare the expected output digests; investigate unexplained differences before treating the process as reproducible.

Build the bounded pilot with the routine incremental path:

```powershell
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore
```

Require exit 0 and record its build receipt. Launch the actual executable identified by that receipt, or the corresponding hosted Windows control fixture; a static contact sheet is supplementary. Do not add fake authorized entries to production navigation to expose a pilot icon. Mark non-pilot items as outside this partial trial.

Observe the actual pinned Krypton controls in Microsoft365Blue and SparkleBlue, with normal, disabled and selected/unfocused states and the available scale settings. Check recognition at 100%, balanced strokes/padding, transparent edges, icon/text spacing, and whether the current Medium Ribbon remains usable at the effective minimum width. The selected tree item keeps the Regular icon and existing highlight; any proposed Filled exception needs a matching source pair and a documented benefit.

Retain screenshots, settings, observed defects and corrections. Complete the full mapping after this trial supports the selected family, export settings and DPI/theme strategy. Pilot success does not establish full resource coverage or final candidate acceptance. Reuse unaffected pilot observations with their original source identity and stated delta; do not relabel them as final-stage execution.

## 3. Complete assets and freeze the final source

Reconcile every actual Ribbon command, all seven Navigation roots and every potentially authorized leaf with the reviewed map. The source baseline has 15 ordinary commands plus optional UpdateCheck, and 39 potential leaves; count the actual candidate rather than assuming these numbers remain fixed. Include `bindingLoad`, which is constructed separately, and any genuinely implemented language command.

Verify the curated SVG subset, committed PNG outputs, manifest/export identities and license attribution. Normal build/package execution must not need a renderer, source SVG directory, installed icon font or a network download. Check flat `<assetStem>_<variant>_<16|20|24|32>.png` names and explicit EmbeddedResource Include items with `MyWHMS.WinForms.Resources.Icons.%(Filename)%(Extension)` logical names and WithCulture=false; no application icon keys belong in Form Designer resources.

Finalize asset, source and test corrections before the final build. If the actual delta touches Designer-owned resources or shared Designer behavior, perform the affected [WF-DESIGN procedure](WF-DESIGN-01-LAPTOP.md) before freezing this source. A code-built Shell/Navigation plus independent neutral PNG change alone does not require a new Designer Save trial. Preserve the existing historical failure independently.

Initialize unique short paths in PowerShell from the repository root and record the post-correction identity:

```powershell
$iconTrialId = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$iconEvidence = "artifacts/WFI01/$iconTrialId"
$iconPackage = "artifacts/WFI01/pkg-$iconTrialId"
New-Item -ItemType Directory -Path $iconEvidence | Out-Null
git rev-parse HEAD | Set-Content "$iconEvidence/source-sha.txt"
git status --short | Set-Content "$iconEvidence/source-status.txt"
```

## 4. One final build, resource checks and affected shell tests

Build once into the new stage, then run the affected checks. Check the exit code after each command and stop on a failure:

```powershell
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory $iconPackage
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Bootstrap.UiIconResourceTests.*' -ResultsDirectory "$iconEvidence/res"
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.ShellIconTests.*' -ResultsDirectory "$iconEvidence/icons"
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.ShellTests.*' -ResultsDirectory "$iconEvidence/shell"
pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory $iconPackage -ResultsDirectory "$iconEvidence/package"
```

Keep each wrapper receipt/XML, command, exit code and positive discovered/executed counts. Skips, not-run cases, stale input refusal and zero discovery are failures. Source, generated images, manifest, resource metadata or test changes after the build require a new stage identity and the affected checks again. Do not reuse a modified stage by renaming a result directory.

The resource suite must inspect the actual compiled neutral assets, required mapping completeness, declared dimensions, transparency and visible content. Check normal/selected tree keys and conditional commands through hosted controls. Culture-independent image lookup is valid even before WF-L10N-01 exists; it does not establish English captions. Restore culture/global state changed by hosted tests.

Use bounded test fixtures or disposable copies for deliberate missing-key/asset controls. Preserve expected failure evidence without changing the accepted stage. An unexpected missing cosmetic image may leave a usable text caption at runtime, but required-map/asset qualification must fail; a generic fallback image or merely non-null object cannot establish the reviewed map. Require the new read-only PackageProbe assertions to inspect the actual hash-verified staged executable's manifest PNG streams, without invoking product types or accidentally reusing the test runner's same-identity application assembly. These checks retain the existing package/startup/dependency behavior, but do not render the Shell and cannot replace the following actual staged launch.

## 5. Staged Ribbon and Navigation observation

Launch the final staged executable outside Visual Studio from an unrelated working directory. Confirm it loads its images from the deployed assembly without a source checkout, loose SVG/PNG directory, renderer, external icon font or network asset request. Record the executable/package identities and the active language.

Inspect the actual Ribbon: small icon plus text, current Medium groups, New/Save/Close, catalogue/preview, appearance/navigation, binding, layout/session and optional update. Check ordinary and disabled Save/binding states, keyboard access and the commands' existing actions. Do not trigger a real update simply to inspect UpdateCheck; use its established controlled fixture for behavior evidence.

Inspect all seven Navigation roots and the actual visible leaves. Combine signed-out, authorized and permission-restricted hosted fixtures to cover the complete map. Hidden destinations must stay hidden. Click and press Enter on representative routes; selecting a node must retain its correct Regular icon, caption and normal highlight. Refresh a controlled session/permission fixture and check replacement nodes use the same mapping without transferring authority.

Observe docked, auto-hidden and floating Navigation, including return/show and normal layout reset. Check icons after each transition; a floating tree may be outside the Shell's control hierarchy. Record tree text/selected destination and pane mode/position. Image refresh should not reconstruct the Shell or document pages; the explicit existing Reset Layout action retains its normal behavior.

## 6. Palettes, DPI and working-state safety

Use the same stable stage for the following observations:

| Dimension | Check |
| --- | --- |
| Palettes | Microsoft365Blue and SparkleBlue, including neutral icon contrast against actual control backgrounds. |
| Image states | Normal, hovered/pressed, disabled, selected and selected without focus as applicable. |
| Scale | 100%, 125%, 150%, 200% where available; 16/20/24/32 physical pixels serve the same logical slot. Also observe any available intermediate/outside-inventory scale (e.g. 175%); use the specification's deterministic source/target sizing and bounded current-owner image policy. |
| Window size | Effective minimum, 900×580 when available, and ordinary/maximized size; required actions and text remain reachable. |
| Monitors | Move the Shell and a floating Navigation pane between differing DPI monitors and back when available; record each owning monitor. |
| Language | Vietnamese; add actual English when implemented WF-L10N-01 resources supply it. Neutral fallback is not English evidence. |
| Accessibility | Readable labels, keyboard access, meaningful accessible captions, visible focus/selection and no meaning carried only by color. |

Record unavailable Windows/DPI/monitor/language combinations as NOT_VERIFIED. Retain logical size/source-selection and repeated transition assertions for nonstandard DPI, including unsupported-size text-only recovery; do not convert those tests into actual visual observations. Do not shrink the central 10.5pt font or change Ribbon size policy to make the icons fit. Check transparent edges at the actual drawn size and after returning to the original monitor; repeated enlargement of an already-scaled bitmap must not blur the result.

Open two local catalogue documents and leave distinct dirty values, including an uncommitted cell/partial decimal such as `1,` where the actual editor supports it. Record control/tab identity, selected row/cell and pending text without real business payloads. Change palette and exercise the implemented image/DPI refresh; confirm values, editor references and command eligibility remain intact. The image update itself must not normalize, commit, save or discard input. When an explicit UI action legitimately takes focus, returning to the editor must retain its pending text/selection.

Attempt normal close and choose Cancel; both edits must remain usable. Review hosted evidence that icon refresh leaves an in-flight/uncertain operation's original identity and normal close/update blocker intact. Do not start a business mutation solely to obtain this observation. Resolve local edits through their normal Save/Discard path before closing; icons add no persistent draft storage.

Run a bounded, recorded repeat of palette changes, applicable DPI transitions, Navigation restore/dock/float and shell close/reopen. Inspect disposal assertions and relevant GDI/image resource measurements where available. Require no disposed-image errors, orphaned callbacks or monotonic accumulation of owned image resources; account for legitimate bounded cache warm-up. Working-set fluctuations alone cannot establish a leak or leak-free result. Keep raw counts/sequence and any unobserved limit explicit.

## 7. Evidence, restoration and closeout

Restore the original UI preferences changed by the trial when using a non-disposable account. Preserve the candidate, receipts, controlled failures and reviewed source assets; do not delete earlier evidence or unrelated user files.

The final receipt includes candidate/tested SHA and dirty delta, pilot versus final identities, actual map coverage, source SVG/license/upstream identity, exporter identity/settings, manifest/PNG/executable/package hashes, build/input identity, locks/toolchain, Windows/Framework, palette/DPI/monitor/language, commands/counts, screenshots and exact limits. Record any backend fixture separately from the icon-only hosted/resource checks.

| Case | Result to record |
| --- | --- |
| ICON-01 | Complete semantic coverage and stable identity. |
| ICON-02 | Fluent Regular selection, representative trial and asset provenance. |
| ICON-03 | Neutral embedded resources and packaged availability. |
| ICON-04 | Medium Ribbon integration and command preservation. |
| ICON-05 | Navigation selection, permission and docking preservation. |
| ICON-06 | Theme, DPI and accessibility. |
| ICON-07 | Editor state and image lifetime safety. |
| ICON-08 | Focused verification and evidence provenance. |

Use PASS / FAIL / BLOCKED / NOT_VERIFIED per assertion. Attach/link a bounded evidence archive with its digest. Preserve prior Designer, language, long-path and other platform qualifications at their actual identities. Record actual desktop evidence, hosted automation, PR CI, merge/main CI and Owner acceptance independently. This procedure does not authorize merge, release publication or closure of unrelated whole-product gates.
