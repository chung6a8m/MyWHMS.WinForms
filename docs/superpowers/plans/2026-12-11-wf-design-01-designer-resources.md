# WF-DESIGN-01 Designer Resource Preservation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let a developer edit, save and reopen the representative WorkbenchForm in Visual Studio while preserving its UI behavior and all application-owned runtime messages.

**Architecture:** Move the ten runtime messages from the Form resource into a standalone embedded resource with a BCL-only accessor. Keep visual properties under Designer ownership, add explicit Form metadata and qualify the resulting source through real IDE saves and focused Windows tests.

**Tech Stack:** .NET Framework 4.8 (`net48`), Windows x64, SDK-style C#, Visual Studio 2022 17.14, pinned Krypton Suite, existing xunit.v3/STA and package harnesses.

**Spec:** [Approved design and DES-01..08](../specs/2026-12-11-wf-design-01-designer-resources.md). Read the [laptop procedure](../../acceptance/WF-DESIGN-01-LAPTOP.md) and [evidence record](../../acceptance/evidence/WF-DESIGN-01.md) with this plan.

## Global Constraints

- Application remains `net48`, Windows 10/11 `x64`; Krypton.Toolkit / Navigator / Docking / Ribbon / Workspace remain exactly `110.26.11.334`; MediatR remains `12.5.0`.
- Use committed `global.json` (`10.0.116`, roll-forward disabled), package locks and existing scripts. Record IDE MSBuild separately from CLI MSBuild. A toolchain change needs its own concrete impact analysis.
- Keep `AutoScaleMode.Dpi`, the 96-DPI design convention and centrally owned Segoe UI 10.5pt body font. Keep constructor work local and deterministic.
- Preserve Vietnamese values, format arguments, early-startup dependency isolation, diagnostic exit codes, existing bindings and disposal. No new localization framework or vendor patch is part of this design.
- Use UTF-8 with BOM and CRLF for project text according to `.editorconfig` / `.gitattributes`; preserve unrelated changes.
- Coordinate heavy work through one build owner; one matching fresh stage supplies the focused tests and PackageProbe. Backend/LocalDB execution is not needed for this client resource defect.
- This is an approved design and implementation plan, delivered in a documentation-only PR. Product implementation and new DES executions are still PLANNED / NOT_VERIFIED. WF-05 retains its accepted delivered scope and historical Designer save FAIL.

## Review Focus

1. Invalid arguments in a package missing Krypton must retain useful text, exit `64` and no modal window; Task 1 tests the actual staged executable.
2. An unsupported UI culture or a missing resource must not make a required message test pass through an empty/key-name fallback; Task 1 checks built resources and actual configuration formatting.
3. The parameterless Form must remain constructible locally, and Designer normalization must preserve ambient font/DPI and control semantics; Task 2 covers hosted controls and Task 3 covers the IDE.
4. A harmless layout edit may normalize collection/property resource names; Task 3 checks values, ordering and persistence while requiring application resources to remain unchanged.
5. A generated Dispose rewrite may drop DetachBindings; Task 2 tests Reset/data-binding cleanup and Task 3 reviews that path after Save.

---

## Baseline and file map

Planning source: `b5a4226cd01991fd5f2f484ddba7c4b1cb78e601`. Inspect current main and the full delta before implementation. The [WF-05 Designer observation](../../acceptance/evidence/WF-05.md#designer-observation) is historical evidence, not a new run at this planning source.

| Action | Path | Responsibility |
| --- | --- | --- |
| Create | `src/MyWHMS.WinForms/Resources/ApplicationStrings.resx` | Ten application-owned runtime strings and unchanged default values |
| Create | `src/MyWHMS.WinForms/Resources/ApplicationText.cs` | BCL-only resource access |
| Modify | `src/MyWHMS.WinForms/Program.cs` | Redirect ReadMessage; expose existing configuration formatter internally for a focused behavior test |
| Modify | `src/MyWHMS.WinForms/Views/WorkbenchForm.cs` | Use application resources for the two runtime states |
| Modify | `src/MyWHMS.WinForms/Views/WorkbenchForm.Designer.cs` | Serializer-compatible visual initialization and preserved cleanup |
| Modify | `src/MyWHMS.WinForms/Views/WorkbenchForm.resx` | Retain Designer-owned resources after runtime-key migration |
| Modify | `src/MyWHMS.WinForms/MyWHMS.WinForms.csproj` | Explicit Form subtype/nesting; verify embedding metadata |
| Create | `tests/MyWHMS.Client.Tests/Bootstrap/ApplicationResourceTests.cs` | Built-resource, culture and actual error-formatting assertions |
| Create | `tests/MyWHMS.Client.Tests/Binding/WorkbenchDesignerTests.cs` | Hosted preview construction, rendered state, Reset and disposal |
| Modify | `tests/MyWHMS.Client.Tests/Packaging/PackageProbeTests.cs` | Assert trusted localized diagnostics and incomplete-package behavior |
| Update at qualification | Evidence, roadmap, acceptance, index and agent guidance | Record actual bounded results and retain historical identities |

AppForm, ClientTheme, PackageProbeHarness, build/test scripts and package locks are reference inputs, not planned edits. If reproduction establishes that one must change, record the reason and expand the impact plan before running broader checks. Other code-built product screens remain outside this Designer migration.

### Task 1: Protect runtime messages and startup diagnostics

**Files:** The two new Resources files, Program.cs, WorkbenchForm.cs, WorkbenchForm.Designer.cs, WorkbenchForm.resx, ApplicationResourceTests.cs and PackageProbeTests.cs from the map.

**Interfaces:**

- Produces `MyWHMS.WinForms.Resources.ApplicationText`, an `internal static class`, with `internal static string Get(string key)`.
- Resource base name is `MyWHMS.WinForms.Resources.ApplicationStrings`; use the accessor's assembly and `CultureInfo.CurrentUICulture`. Preserve the existing missing-key `string.Empty` fallback; required-message tests must assert actual values and cannot accept that fallback.
- Keep `Program.ReadMessage(string key)` as the early-startup wrapper. Change only the visibility of the existing `Program.FormatConfigurationError(ClientConfigurationException exception)` to `internal static string` for direct tests; retain its mapping/format semantics. Existing `InternalsVisibleTo("MyWHMS.Client.Tests")` is sufficient.
- Consumes the exact ten-key mapping and values in the approved spec and baseline resource. No reference to a Form type, Krypton, DI or configuration loading is introduced into ApplicationText.

- [ ] **Step 1: Capture the defect before editing.** Follow the laptop baseline procedure in a task-owned checkout. Record the exact old source, temporary Form metadata if needed, real Save diff and key changes. Reuse an accessible original raw trial only with its original SHA/digest and a complete source comparison; otherwise reproduce. A current inaccessible IDE leaves reproduction NOT_VERIFIED and the historical FAIL intact.
- [ ] **Step 2: Add the failing resource contract.** In namespace `MyWHMS.Client.Tests.Bootstrap`, give ApplicationResourceTests the Unit trait. `RequiredMessages_AreEmbeddedAndPreserveValues` reads the planned manifest resource from the built application assembly; checks all ten keys and their baseline values, including the exact configured/unconfigured sentences; rejects null, empty and key-name substitutes. Before migration, the new resource set must be absent and this assertion must fail for that reason.
- [ ] **Step 3: Migrate the ten keys and consumers.** Add ApplicationStrings and ApplicationText.Get, change Program.ReadMessage and the runtime Form constructor, remove the stale `resources.GetString("UnconfiguredStatus")` use in InitializeComponent and give that label a Designer-owned preview value. All ten old runtime entries move together; resource strings keep their original text and placeholders. Program's NoInlining boundaries, WriteSafeError best-effort catch and exit-code behavior remain intact.
- [ ] **Step 4: Cover culture and actual configuration routes.** `UiCultureFallback_PreservesDefaultMessages` checks `vi-VN` and `en-US` against neutral Vietnamese defaults at this Designer-only stage, saving/restoring thread culture in `finally`. The separately approved [WF-L10N-01 plan](2026-12-11-wf-l10n-01-client-languages.md) later replaces the `en-US` assertion with actual English and uses an unsupported culture such as `fr-FR` for neutral fallback; do not retain a Vietnamese-English expectation after that follow-up. `ConfigurationErrors_FormatSourceKeyAndGuidance` exercises Program.FormatConfigurationError for InvalidJson, InvalidEndpoint, TooLarge and Unreadable using a User-source exception; assert `client.settings.json`, `Server:BaseUrl`, the appropriate Vietnamese corrective guidance and no unreplaced placeholders. Expose the existing formatter internally as specified; do not extract a new service. Add these tests to the existing serialized Desktop collection if they alter shared culture state.
- [ ] **Step 5: Strengthen staged diagnostics.** Existing invalid-argument cases must also assert the trusted InvalidArguments sentence in the harness's sanitized `stderr.txt`. The existing missing-dependency probe must assert ProbeFailure. Add `InvalidArguments_WithMissingKrypton_KeepDiagnosticExit` using only a disposable clone with Krypton.Toolkit.dll removed: invalid arguments still return `64`, no window/report is observed and the useful message remains. Preserve the original stage and privacy assertions. The current harness already retains the trusted diagnostic strings; do not widen log capture.
- [ ] **Step 6: Run focused tests on Windows.** Run the incremental build and resource command below; expected result is a positive discovered count with zero failures/skips/errors. Run the package command only after a fresh stage exists, using the same build identity. If any message lookup or formatting assertion still fails, fix the mapping before moving on.
- [ ] **Step 7: Commit the coherent runtime-resource change.** Review explicit product/test paths and the semantic old/new resource comparison. Do not include baseline trial mutations or generated artifacts.

```powershell
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Bootstrap.ApplicationResourceTests.*' -ResultsDirectory artifacts/WFD01/r
```

### Task 2: Make the representative Form reliably editable

**Files:** MyWHMS.WinForms.csproj, WorkbenchForm.cs, WorkbenchForm.Designer.cs, WorkbenchForm.resx and WorkbenchDesignerTests.cs.

**Interfaces:**

- Consumes ApplicationText.Get from Task 1.
- Retains both existing public WorkbenchForm constructors and their behavior; no service dependency enters the parameterless constructor.
- Produces hosted Unit cases in `MyWHMS.Client.Tests.Binding.WorkbenchDesignerTests`, using `[Collection("Desktop")]` and existing ShellTests hosting helpers. These are runtime assertions, not claims to automate Visual Studio.

- [ ] **Step 1: Add behavioral assertions.** `Preview_ConstructorsRenderExpectedLocalState` covers parameterless, unconfigured and configured construction using temporary configuration directories and a nonsecret endpoint. Assert the actual configurationStatus text, representative Vietnamese labels/AccessibleName, two ComboBox entries and three ordered read-only ListView rows. `Preview_ResetAndDisposePreserveBindingLifetime` edits SampleText through the control, verifies Reset eligibility and clearing, disposes the Form, asserts bindings are cleared and further ViewModel/command notifications do not update a disposed view. Use observable control behavior and bounded cleanup assertions rather than timing-dependent GC counts.
- [ ] **Step 2: Add precise metadata.** Use `Compile Update="Views\WorkbenchForm.cs"` with `SubType=Form`; set the Designer source and Form resource DependentUpon to WorkbenchForm.cs as in the spec. Use Update for existing SDK items. Keep ApplicationStrings independent of the Form and inspect the compiled manifest name. Do not add a resource code generator that requires an IDE-only generation step.
- [ ] **Step 3: Normalize only the affected Designer representation.** Inspect Localizable/Language on the actual Form and preserve resource-backed UI text. Let the supported Designer write its property/collection representation. Preserve the 96-DPI baseline, `AutoScaleMode.Dpi`, central font ownership, scroll/input layout, events and DetachBindings disposal. Review Selection.* and List.* by rendered meaning; Designer property key renaming is allowed if all consumers and UI values remain correct.
- [ ] **Step 4: Run the affected preview cases.** Rebuild after source changes and run the focused command below. If shared AppForm/theme changes become necessary, stop calling the impact isolated to WorkbenchForm and include representative affected screens in the revised plan.
- [ ] **Step 5: Commit reviewed metadata and stable serialization.** Separate legitimate normalization from unrelated IDE solution formatting. A generated diff is accepted because its behavior is reviewed, not because the IDE produced it.

```powershell
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.WorkbenchDesignerTests.*' -ResultsDirectory artifacts/WFD01/u
```

### Task 3: Qualify real Save/reopen and the resulting package

**Files:** [WF-DESIGN-01-LAPTOP.md](../../acceptance/WF-DESIGN-01-LAPTOP.md), the task-owned trial diffs and [WF-DESIGN-01 evidence](../../acceptance/evidence/WF-DESIGN-01.md). Runtime files change only if the trial identifies a real defect.

**Interfaces:**

- Consumes the committed candidate from Tasks 1 and 2 and the existing Build-Client/Test-Client interfaces.
- Produces DES-01..08 observations with actual tested SHA, any dirty patch/digest, environment and post-save build/package identities.

- [ ] **Step 1: Establish the candidate and environment.** Use the declared VS2022 build and Designer mode with recorded Windows/Framework/DPI inputs. Use the 96-DPI design convention; retain unavailable platform conditions as NOT_VERIFIED. Record a before-save key/value map for ApplicationStrings and semantic assertions for the Form resources.
- [ ] **Step 2: Execute two actual dirty saves.** Follow the laptop procedure: change one harmless layout property, Save, close/reopen and prove the changed property persisted; change it back through Designer, Save and close/reopen again. Capture the source/resource diffs after each cycle and verify ApplicationStrings was untouched. A no-op Save without a dirty document does not replace either cycle.
- [ ] **Step 3: Build the source that Designer actually saved.** Without first reverting the trial, create one new short-path package and execute both focused Unit groups plus PackageProbe from that build. Inspect the preview through ShellForm's Preview command as well as the automated cases. Inspect minimum-size scrolling and the recorded palette/font/DPI; broaden only if the generated diff reveals a concrete shared effect.
- [ ] **Step 4: Prove a required key cannot disappear unnoticed.** In a disposable trial, temporarily remove one application key, rebuild and require the resource assertion to fail for the missing value. Preserve the expected-failure receipt/patch; restore the key and rebuild before reporting PASS. This control does not run against or mutate an accepted stage.
- [ ] **Step 5: Reconcile trial and final candidate.** Keep any necessary normalization only after review. Record dirty trial patches separately. If product inputs change after the successful run, execute the affected checks again on the new inputs. A documentation-only final delta can reuse execution with its original tested SHA and complete comparison; never relabel it as execution at a newer SHA.

After both Save cycles, the following commands use one stage. Choose a fresh suffix for each package trial because Build-Client refuses a nonempty stage; keep ResultsDirectory outside it. These are planned implementation commands and are not runnable acceptance for the documentation-only PR.

```powershell
$wfDesignTrial = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$wfDesignStage = "artifacts/WFD01/pkg-$wfDesignTrial"
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory $wfDesignStage
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Bootstrap.ApplicationResourceTests.*' -ResultsDirectory artifacts/WFD01/r
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.WorkbenchDesignerTests.*' -ResultsDirectory artifacts/WFD01/u
pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory $wfDesignStage -ResultsDirectory artifacts/WFD01/p
```

Require each command to finish successfully before continuing. Expected passing suites discover at least one test, record zero failures/errors/skips/not-run and use the current build/input identity. The negative control requires an assertion failure in an actually started test; a stale-build preflight error or zero-test run is not the intended control. The known long-path PackageProbe limitation keeps its historical result; use bounded paths for this trial.

### Task 4: Record bounded qualification and prepare implementation review

**Files:** `docs/acceptance/evidence/WF-DESIGN-01.md`, `docs/roadmap/ROADMAP.md`, `docs/acceptance/ACCEPTANCE.md`, `docs/INDEX.md`, `AGENTS.md`; add only a resolution link to historical WF-05 evidence when qualification exists.

**Interfaces:** Consumes Task 3 receipts; produces an independently reviewable implementation PR with exact executed/reused identities and DES dispositions.

- [ ] **Step 1: Complete the impact/evidence tables.** Map DES-01..08 to the Designer portion of WF-BASE-05 and affected WF-BASE-03/07 plus WF-UI-02/04/05/10 subsets. Preserve historical FAIL evidence, unavailable conditions and all original tested SHAs.
- [ ] **Step 2: Inspect the entire candidate delta and required CI.** Current Client CI has no documentation path filter: Windows net48 foundation and validate run on every PR, including the planning PR. Preserve the configured checks; CI runtime/build PASS is separate from interactive Designer PASS. No broader backend execution is required for an unchanged backend/transport contract.
- [ ] **Step 3: Request independent review of the concrete implementation.** Include the resource migration map, early-startup behavior, Designer diff, post-save package evidence and remaining qualifications. Fix actionable findings with appropriately affected rechecks.
- [ ] **Step 4: Prepare closeout for the qualified subset.** Implementation acceptance and merge follow the authorization actually given for that work. After an authorized merge, record the separate merge/main CI identity. Close only the verified Designer/resource defect; other open G-FOUNDATION and product cases retain their own dispositions.

## Recovery if qualification fails

Retain the failed diff and receipt. Revert only task-owned experimental edits when restoring a known state; do not restore arbitrary keys automatically after every Save, suppress Designer writes or overwrite user edits. If application resources are isolated but a Designer-owned property is still lost, reduce that specific control/serializer case on the pinned stack before proposing a vendor or toolchain change. Keep usable completed work reviewable and the failing DES case visible.
