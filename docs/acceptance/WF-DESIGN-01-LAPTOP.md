# WF-DESIGN-01 laptop qualification — Designer save and resources

Use this procedure to repeat qualification of the [approved design](../superpowers/specs/2026-12-11-wf-design-01-designer-resources.md). The [WF-DESIGN-01 evidence](evidence/WF-DESIGN-01.md) records the executed candidate and retains a link to the historical [WF-05 Designer FAIL](evidence/WF-05.md#designer-observation).

## 1. Prepare the isolated candidate

Use a short-path checkout of the implementation candidate. The existing checkout can be used when directed by the Owner. Record its exact SHA and `git status --short` before opening the IDE. Preserve unrelated changes and existing evidence.

Use Windows 10/11 x64, .NET Framework 4.8, Visual Studio 2022 17.14 with .NET desktop development and the Framework Developer Pack, the exact SDK selected by current `global.json`, and PowerShell 7.2+. Record full actual versions. The historical IDE was `17.14.37906.3`; use that build for comparison when available, otherwise identify the version delta. Do not change package pins or `global.json` for the trial.

Record Windows edition/build, Framework release/runtime, SDK/MSBuild/compiler, VS version, active solution configuration/platform, lockfile hashes, display scale, monitor arrangement and palette. One recorded environment does not qualify the other target OS or every DPI setting. No backend, SQL instance, credentials or authenticated business action is needed.

From the repository root, initialize a unique short evidence path in PowerShell:

```powershell
$designerTrialId = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$designerEvidence = "artifacts/WFD01/$designerTrialId"
$designerPackage = "artifacts/WFD01/pkg-$designerTrialId"
New-Item -ItemType Directory -Path $designerEvidence | Out-Null
git rev-parse HEAD | Set-Content "$designerEvidence/source-sha.txt"
git status --short | Set-Content "$designerEvidence/status-before.txt"
```

Before the first save, retain the ten application resource keys, exact values and placeholder map, the Form's designer/resource files and their digests. Treat the source map as a before/after comparison; independent required-message tests still verify the compiled resource set.

If the candidate has not yet been built, run a locked build using the existing script. Record any additional IDE build and its configuration separately. Avoid building a package before it is needed.

```powershell
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore
```

## 2. Establish the current failure/control boundary

The historical report is evidence of two removed status keys. It does not prove the present candidate fails or that the other eight keys were deleted. If a current pre-fix reproduction is needed, use a separate disposable revision, capture its temporary subtype change and save diff, then return to the implementation candidate. Do not mix those changes with a passing trial.

A missing-key negative control belongs to focused resource regression work: remove a required application key temporarily, build and run the affected assertion, retain the expected failure, then restore it. Keep the control's SHA/dirty patch separate. A successful baseline build is not a substitute for demonstrating the defect or the regression's detection.

## 3. Two real dirty Designer cycles

Open `MyWHMS.WinForms.sln`. Open `WorkbenchForm.cs` with **View Designer** or **Shift+F7** using committed project metadata. Do not add a temporary subtype to make the candidate pass. Capture the visible surface and available command for DES-01. The parameterless construction must remain local-only.

For **cycle 1**:

1. Record the current value of one harmless layout property, such as a selected control's margin. Change it to a distinct nearby value in the property grid so the designer becomes dirty. Record the control/property and both values.
2. Save, close the design surface, then reopen it. Confirm the intended edit persisted and representative controls still render.
3. Capture the source/resource/solution diff, resource key/value/placeholder map and screenshots or precise observations. Identify expected layout edits, harmless normalization and unexpected semantic changes separately.

For **cycle 2**, make another explicit harmless property change, or restore the first property's original value through Designer. Again save the dirty surface, close and reopen. Record the second values, diff and resource comparison. An unchanged file followed by Ctrl+S does not constitute the second cycle.

After each cycle, require the application-owned ten-key map to be unchanged. The Designer may normalize names or representation in its own `.resx`; check the resulting values and active references instead of requiring every historical generated key name or whitespace sequence to survive.

Review all generated changes for captions, `AccessibleName`, ComboBox items, ListView rows/subitems, collection order, `AutoScaleMode.Dpi`, the `96F,96F` baseline, font/palette ownership, docking/layout/scrolling and binding cleanup. Confirm `DetachBindings` and component disposal were not erased. Investigate an unexpected difference before continuing; compile after cycle 1 only if that difference needs an early check.

Save the complete dirty patch without staging unrelated files:

```powershell
git diff --binary --output="$designerEvidence/after-save.patch"
git status --short | Set-Content "$designerEvidence/status-after-save.txt"
Get-FileHash "$designerEvidence/after-save.patch" -Algorithm SHA256 |
    Format-List | Out-File "$designerEvidence/after-save-patch-sha256.txt"
```

`git diff` does not include untracked files. If any relevant file was created, retain its contents/digest and account for it explicitly. Preserve per-cycle diffs/maps as well as the final delta. Inspect IDE solution rewrites rather than silently discarding them before recording the evidence.

## 4. Build and verify the post-save result

Close the design surface and settle any pending IDE save. Keep the inspected source stable. Use one fresh stage after both cycles for the locked build, focused suites and PackageProbe:

```powershell
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory $designerPackage
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Bootstrap.ApplicationResourceTests.*' -ResultsDirectory "$designerEvidence/r"
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.WorkbenchDesignerTests.*' -ResultsDirectory "$designerEvidence/u"
pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory $designerPackage -ResultsDirectory "$designerEvidence/p"
```

Require each command to succeed before proceeding. The package path must be new or empty, and results must stay outside it. Reuse the same compatible build output for these tests. Retain build receipt, test receipts/XML, console logs, input/output inventories and package manifest. Zero discovered tests, skipped/not-run cases and errors are failures. The runner checks input identity; rebuild if code/resources change after compilation.

The resource suite must verify all ten required values from the post-save assembly, the emitted manifest name, configuration placeholders and `CurrentUICulture`/neutral fallback. Unsupported culture fallback returns the neutral Vietnamese text; it is not an English translation test. After the separately approved [WF-L10N-01](WF-L10N-01-LAPTOP.md) adds English, `en-US` must resolve actual English and a culture outside the supported pair (for example `fr-FR`) supplies the neutral-fallback check. The hosted suite must assert both status states, controls/collections, Reset and cleanup on actual Windows controls.

PackageProbe must retain its existing no-window, exit-code and disposable missing-dependency checks and assert the expected useful localized diagnostic text. The existing sanitized `stderr.txt` captures the trusted messages; do not weaken redaction to collect arbitrary exception or environment text. No product installation/update or backend run is required.

Visual Studio can create a local `.csproj.user` import. If the locked build rejects that effective input, preserve the file outside the project evaluation path during the build. Use fresh output after restoring a negative-control resource file so its old timestamp cannot select the earlier compiled resource.

## 5. Observe the actual preview

Start the fresh staged executable outside Visual Studio. It opens the current Shell; open its preview action to exercise `WorkbenchForm`. The normal Shell starting successfully alone does not exercise the resource fix.

Observe the unconfigured status and a valid nonsecret configured-endpoint status. Use disposable settings/profile fixtures or back up and restore only the affected settings file. Preserve existing user data. Do not sign in or send backend requests. Also inspect the configured/unconfigured constructor assertions from the hosted test receipt.

Check localized captions and accessibility names, both ComboBox values, ListView rows/subitems, font appearance, scrollable minimum-size layout, Tab navigation and Reset. Enter Vietnamese sample text, reset it and close the preview normally. Record exact scale/palette; inaccessible scales, mixed monitors or OS variants remain NOT_VERIFIED.

If a generated source change affects shared font/theme/layout code, stop treating this as a one-Form qualification. Expand the impact plan to the affected representative controls and record the reason.

## 6. Review normalization and final identity

Review the two cycle diffs before deciding which stable Designer normalization belongs in the implementation. Preserve the original trial archive even if a deliberate layout edit is restored. A later source restoration or normalization commit changes the candidate; run the affected verification on its actual inputs and preserve the prior dirty-trial identity.

If the final candidate differs only by evidence/documentation, record the complete delta and retain the original tested SHA/patch. If generated code, resources, metadata or runtime consumers differ, do not rebrand the earlier build as final-candidate execution. Apply the [testing policy](../engineering/TESTING_CI_POLICY.md) to the affected checks.

## 7. Receipt and result table

The archive must include source SHA, clean/dirty status, both cycle patches/maps, final patch SHA-256, relevant untracked-file digests, exact environment/toolchain/lock identities, commands/exit codes/test counts, build/package/executable digests, raw receipts and screenshots or precise IDE observations. Record timestamps with timezone, actual observed DPI/palette, and backend `NOT_APPLICABLE` with the client-only scope reason.

| Case | Record the observed outcome |
| --- | --- |
| DES-01 | Open command, committed metadata and actual VS surface. |
| DES-02 | Both dirty cycles, persisted intentional edits and unchanged application message map. |
| DES-03 | Post-save assembly, ten messages, formatting and culture fallback. |
| DES-04 | Local parameterless construction and configured/unconfigured preview controls. |
| DES-05 | Font/DPI/layout/scrolling/Reset and disposal preservation. |
| DES-06 | Staged localized diagnostics, exits, no-window and missing-dependency behavior. |
| DES-07 | Exact post-save build/tests and separately recorded candidate PR CI. |
| DES-08 | Complete provenance, including dirty source and evidence boundaries. |

Use PASS / FAIL / BLOCKED / NOT_VERIFIED per case and sub-observation. Attach/link the archive with its digest in the evidence record. Do not include credentials, cookies or business payloads. CI build success is separate from interactive Designer qualification; merge/main CI and Owner acceptance remain distinct later records. The historical WF-05 FAIL and unrelated product-gate qualifications remain visible.
