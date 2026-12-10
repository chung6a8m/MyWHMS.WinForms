# WF-01A KGySoft View Binding Qualification Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Compare a small native View adapter with KGySoft.CoreLibraries 10.5.1 on the same local WinForms/Krypton catalogue and record an evidence-based bounded/partial/native decision.

**Architecture:** Keep CommunityToolkit commands and state, reuse the existing shell and per-page scopes, and place KGySoft behind a small View-side binding owner. Both paths share command/error/dispatcher semantics; only property/event plumbing differs. Add local read/projection pages without changing the existing synchronous document save pipeline.

**Tech Stack:** net48 x64, C# 12, SDK 10.0.116; Krypton 110.26.11.334, CommunityToolkit.Mvvm 8.4.2, FluentValidation 11.12.0, xunit.v3.mtp-off 4.0.4; candidate KGySoft.CoreLibraries 10.5.1.

**Spec:** [WF-01A qualification contract](../specs/2026-12-10-wf-01a-kgysoft-binding.md), [client architecture](../../architecture/CLIENT_ARCHITECTURE.md), [acceptance](../../acceptance/ACCEPTANCE.md).

## Global Constraints

- Planning base is `dc89a35b4f6659b6644b4ffc3b3d7a928bc3ddc4`; refresh main and inspect its complete delta before implementation. Use one independent implementation branch/PR; do not execute tasks as part of this documentation commit.
- WF-01 stays MERGED / OWNER_ACCEPTED / CLOSED (delivered scope). WF-02 remains the next backend/business integration increment; the trial is local and does not depend on HTTP or SQL.
- Application target `net48`; Windows 10/11 x64. Keep C# 12, SDK `10.0.116` and `global.json` unchanged.
- Keep all five Krypton packages at `110.26.11.334`, CommunityToolkit.Mvvm at `8.4.2`, FluentValidation at `11.12.0`, MediatR at `12.5.0`, and the existing xunit.v3.mtp-off `4.0.4` runner. The only new candidate dependency is exactly `KGySoft.CoreLibraries` `10.5.1`.
- CommunityToolkit owns observable state, `CanExecute`, async execution and cancellation. KGySoft types stay inside View-side binding implementation. FluentValidation remains the rule system; no second validation or model-base hierarchy.
- Sample input, results and errors stay in RAM. No HTTP, SQL, credentials, disk drafts, operation journals, persistence of binding mode or production data.
- Keep `ShellForm.SaveActive`, `IEditor.TrySave`, document promotion and `CloseGuard` behavior. No wholesale grid/master/Designer rewrite, extra executable/project, generic UI framework or vendor patch.
- One coordinator schedules builds/desktop tests. Use existing receipts and short `artifacts/WF01A` paths; retain original SHAs for reused evidence. All tasks and runtime cases below are pending.

## Review Focus

- A command becomes ineligible after Enabled was painted, or its parameter changes: Task 2 tests execution-time checks and refresh.
- A fake ignores cancellation and finishes after explicit Cancel with unchanged context/key, after selection/context change or after close/reopen with the same ID: Task 3 tests cancellation, generation, new page Key and single-flight until settlement.
- A UI callback is queued before disposal, or an event source outlives its View: Tasks 2/3 test late callbacks and 20 disposal cycles.
- Global PropertyChanged or two-way initialization silently leaves stale UI/overwrites input: Task 2 tests named/global notifications and initial direction.
- An async test returns through a synchronous Action, leaks its STA fixture after a timeout, or a catalogue change drops pending grid text: Tasks 2/4 test the awaited harness, timeout cleanup and the original real-shell regressions.

---

## File and responsibility map

Paths below are future changes unless marked existing; keep them in the existing host/test projects.

| Paths relative to repository root | Responsibility |
| --- | --- |
| Existing `Directory.Packages.props`, `src/MyWHMS.WinForms/MyWHMS.WinForms.csproj`, both `packages.lock.json` | Add exact candidate and regenerate actual locks only during implementation. |
| Existing `src/MyWHMS.WinForms/Bootstrap/DependencyProbe.cs`, `tests/MyWHMS.Client.Tests/Packaging/PackageProbeTests.cs`, dependency notices/provenance | Qualify selected runtime asset and packaged presence, record license/source. |
| New `src/MyWHMS.WinForms/Views/Bindings/ViewBindings.cs` | Small per-View owner, Native/KGySoft mode and text/label/event binding leases; keep the mode internal to qualification. |
| New `src/MyWHMS.WinForms/Views/Bindings/ToolkitCommandBinding.cs` | Shared standard ICommand/IAsyncRelayCommand execution and Enabled/error handling, independent of backend choice. |
| New `src/MyWHMS.WinForms/Views/Bindings/WinFormsDispatcher.cs` | net48-safe UI posting with lifetime/disposal checks. |
| New `src/MyWHMS.WinForms/ViewModels/BindingPreviewViewModel.cs` | Local observable fixture, injected async delegate, input/result/error, request generation and cancellation. |
| New `src/MyWHMS.WinForms/Views/BindingPreviewView.cs`, `BindingStrings.resx` | Identical Krypton trial composition for both modes; no business save or persistent settings. |
| Existing `src/MyWHMS.WinForms/Views/ShellForm.cs`, `PageContent.cs`, `ShellStrings.resx` | Reachable catalogue pages, shared active trial Ribbon projection and existing per-page disposal. |
| New `tests/MyWHMS.Client.Tests/Binding/ViewBindingTests.cs`, `BindingLifecycleTests.cs` | Same contract assertions for both modes, deterministic async and lifetime scenarios. |
| Existing `tests/MyWHMS.Client.Tests/Binding/ShellTests.cs` | One awaited harness extension; preserve current synchronous callers and Desktop serialization. |
| New `docs/acceptance/evidence/WF-01A.md`; existing catalogue, index, roadmap and dependency notices | Actual comparison, adoption outcome, exact verification identities and limits. |

Do not create a general pluggable binding system. Two bounded paths inside `ViewBindings` are sufficient. Split a helper only if the implementation becomes difficult to review; preserve the signatures/ownership below.

## Verification commands used by the tasks

Run from repository root on the qualified Windows environment. Refresh a build receipt after changing source/locks before running tests. Initial lock regeneration is explicit in Task 1; subsequent builds use locked restore. Focused loops below omit staging. Build-Client rejects a nonempty PackageDirectory: use fresh, short, distinct stage paths in Task 1 and final Task 4, and preserve prior staged evidence.

```powershell
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.ViewBindingTests.*' -ResultsDirectory artifacts/WF01A/bind
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.BindingLifecycleTests.*' -ResultsDirectory artifacts/WF01A/life
```

Expected: build exits 0, meaningful selected cases execute, no failures/errors/skips/not-run, matching source/effective inputs in receipts. A zero-test run is a failure. Use `-Method` exactly as the existing native runner wrapper supports; no new runner, MTP switch or `dotnet test` substitution.

### Task 1: Establish the candidate package and native reference

**Files:** Modify central versions, host csproj, both locks, `Bootstrap/DependencyProbe.cs`, `Packaging/PackageProbeTests.cs`, `docs/references/DEPENDENCY_NOTICES.md`, `docs/references/SOURCE_PROVENANCE.md`, `src/MyWHMS.WinForms/THIRD-PARTY-NOTICES.txt`. Create `docs/acceptance/evidence/WF-01A.md` with pre-run impact, no passing results.

**Interfaces:** Consumes current lock/probe/build-receipt contracts. Produces a locked `10.5.1` candidate whose `CommandBindingsCollection` assembly can load from staged net48 output. No View behavior changes yet.

- [ ] Record current main/base, package/harness/UI impact, cases WF-BIND-01..10 and planned commands. Preserve WF-01 tested SHA `e316f552b3f177e790ff1ef076791e3045c08c14` separately from the docs planning base.
- [ ] Add `KGySoftCandidateLoadsFromStagedNet48Output` to PackageProbeTests: launch the staged probe, assert successful KGySoft type/assembly loading and the actual recorded asset identity. Demonstrate failure after removing only the candidate assembly from a disposable package clone; preserve the original stage. Update both existing required-assembly allowlists and exact report-key assertions for the added probe fields, including actual informational version (or explicit absence). Resolve the actual candidate type, not only the assembly name. Do not confuse package version with AssemblyVersion or add a hardcoded false 10.5.1 assembly-version assertion.
- [ ] Pin `<PackageVersion Include="KGySoft.CoreLibraries" Version="[10.5.1]" />`, add the host PackageReference, then regenerate both actual locks with `dotnet restore MyWHMS.WinForms.sln --configfile NuGet.config --force-evaluate --verbosity minimal -p:Platform=x64 -m:1`. Inspect the full graph; do not hand-edit a lock or upgrade unrelated packages.
- [ ] Extend the existing dependency probe and notices/source mapping. Confirm the candidate API against tag `v10.5.1`/commit `b156e3056ae0e90b936ec9160f61adf50f7c03aa`; prefer API usage over copied demo helpers.
- [ ] Run `pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory artifacts/WF01A/pkg-t1-01`, then `pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory artifacts/WF01A/pkg-t1-01 -ResultsDirectory artifacts/WF01A/probe-t1`. If repeating a staged build, choose a new short suffix and pass that identical path to PackageProbe. Record asset/file versions, restore delta and observed runtime status. Package/source inspection alone is not a runtime PASS. If package qualification cannot pass after the bounded remedy, retain the failed/blocked receipt and proceed to Task 4's native rollback; dependent KGySoft cases remain NOT_VERIFIED, rather than forcing Tasks 2/3 to pass.
- [ ] Commit the package qualification slice with message `build: qualify KGySoft 10.5.1 binding candidate`.

### Task 2: Implement and compare the bounded binding contract

**Files:** Create `Views/Bindings/{ViewBindings,ToolkitCommandBinding,WinFormsDispatcher}.cs`, `Binding/ViewBindingTests.cs`; modify `Binding/ShellTests.cs` only for the awaited helper.

**Interfaces:** Define these internal APIs in the files above (ordinary System/WinForms/Krypton/Toolkit types; no KGySoft type in consumer signatures):

```csharp
enum ViewBindingMode { Native, KGySoft }

// Created on the UI thread after owner has a handle; disposed by the View.
ViewBindings(Control owner, CancellationToken lifetime,
    ViewBindingMode mode, Action<Exception> reportError);
void BindText(KryptonTextBox control, INotifyPropertyChanged source,
    string propertyName);
void BindLabel(KryptonLabel control, INotifyPropertyChanged source,
    string propertyName);
ToolkitCommandBinding BindCommand(KryptonCommand source,
    System.Windows.Input.ICommand command, Func<object?> parameter);
void Dispose();

// Owned by ViewBindings; no command ownership implied by a visual binding.
Task ToolkitCommandBinding.ExecuteAsync();
void ToolkitCommandBinding.Refresh();
void ToolkitCommandBinding.Dispose();

WinFormsDispatcher(Control owner, CancellationToken lifetime);
bool TryPost(Action update);

// Add alongside RunShell(Action<...>); do not pass async lambdas to Action.
internal static void RunShellAsync(
    Func<Form, string, KryptonNavigator,
        Func<string, KryptonRibbonGroupButton>, Task> inspect,
    TimeSpan? timeout = null);
```

`ViewBindings` and `ToolkitCommandBinding` implement IDisposable. Constructor-like lines above name the containing type, not free functions. Reuse one command executor and dispatcher for both modes. The Native path may use small disposable handlers; the KGySoft path uses its binding collection for subscriptions/projections. For rebinding a target/property, replace and dispose only its old lease before attaching a new source (the void binding methods own that lease internally); never stack bindings or detach unrelated targets. Each ViewBindings owns a linked scope CTS for dispatcher callbacks; disposing it invalidates queued callbacks without cancelling a shared Toolkit command. `BindText` consumes UI-thread model updates; worker command notifications and queued projections use the dispatcher. `TryPost` returns false if already obsolete and rechecks obsolescence when executed. Unexpected callback failures go to the specified error boundary, never an empty catch.

- [ ] Add paired `[Theory]` cases for both modes: `InitialTextAndRoundTripPreserveVerbatimInput` (initial `Đơn mua 01`, then `1,` and spaces), `NamedAndGlobalNotificationsRefreshOnlyTheBoundView`, and `RebindingDetachesThePreviousSource`. Assert values and callback counts, not implementation types.
- [ ] Add `SharedCommandSourcesRefreshAndRecheckEligibility`: one Toolkit command and KryptonCommand drive an actual button/Ribbon source; initial false, enable, parameter A -> B/null, one action per invocation, and zero actions when eligibility changes after the last UI refresh. Call Refresh when a parameter change has no command notification.
- [ ] Add `AsyncFailureIsObservedOnceAndAllowsExplicitRetry`: a controlled TaskCompletionSource keeps the first operation pending, a second invocation is rejected, completion/fault restores availability, input remains exact, failure is reported once and a later explicit action succeeds.
- [ ] Add `WorkerNotificationAndQueuedCallbackRespectUiLifetime`: worker raises CanExecuteChanged; record control update thread ID, queue an update, dispose its scope before delivery, assert no later write/exception. Do not update a native DataBindings source arbitrarily from a worker and call that supported.
- [ ] Extend the STA harness with RunShellAsync, preserving the default 30-second callback bound, real message pump, Desktop serialization and cleanup. Use a responsive-STA timeout path independent of callback completion: invalidate the fixture, close/dispose it and exit its message loop on the STA, observing thread exit with a bounded cleanup allowance. Do not merely time out the caller's Join and abandon a live fixture. Prevent a late callback from reopening or updating a disposed fixture. `AwaitedStaFailureReachesTheRunner` must throw after an await and be observed by the test; add `PendingStaCallbackTimeoutDisposesFixtureAndExitsThread` with a controlled incomplete task and short injected timeout, verifying cleanup and timeout failure before the next Desktop test. A blocked message pump is a bounded harness failure, not successful cleanup; do not use Thread.Abort or unbounded joins. Retain the existing synchronous wrapper and locally await/catch framework async-void boundaries.
- [ ] Run the focused cases to observe the intended failure, implement the minimal helpers, then rerun against the same oracles. KGySoft global property notifications may need a small explicit adapter; if parity cannot be met, retain the actual failing receipt, mark dependent unexecuted cases NOT_VERIFIED and choose the bounded partial/native outcome in Task 4 rather than changing the oracle. Native/shared regressions must still pass on the final retained code. No nested-property engine or generic conversion framework.
- [ ] Commit with message `feat: add bounded native and KGySoft view bindings`.

### Task 3: Integrate the local trial with existing page ownership

**Files:** Create `ViewModels/BindingPreviewViewModel.cs`, `Views/BindingPreviewView.cs`, `Views/BindingStrings.resx`, `Binding/BindingLifecycleTests.cs`; modify `Views/ShellForm.cs`, `Views/PageContent.cs`, `Views/ShellStrings.resx`. Preserve the existing WorkbenchForm and business editor sources.

**Interfaces:** Consume Task 2 helpers. Produce:

```csharp
BindingPreviewViewModel(Func<string, CancellationToken, Task<string>> load,
    CancellationToken lifetime, Guid pageKey, string context);
string InputText { get; set; }
string SelectedKey { get; set; }
string ResultText { get; }
string ErrorText { get; }
IRelayCommand ResetCommand { get; }
IAsyncRelayCommand<string> LoadCommand { get; }
System.Windows.Input.ICommand CancelCommand { get; }
void ChangeContext(string context);
void ReportBindingError(Exception error);
void Dispose();

BindingPreviewView(PageSession session, ViewBindingMode mode);
BindingPreviewView(PageSession session, ViewBindingMode mode,
    Func<string, CancellationToken, Task<string>> load);
BindingPreviewViewModel ViewModel { get; }
KryptonCommand LoadUiCommand { get; }
```

The ViewModel inherits Toolkit ObservableObject and is IDisposable; each preview View owns one instance. The View derives AppUserControl, not IEditorView. `InputText` and `SelectedKey` are raw strings (fixture keys A/B). Load is eligible only for a nonempty current key matching its parameter, a live generation and no running load. Context/selection change and explicit Cancel invalidate the active request's generation before requesting cancellation; linked command/page cancellation, captured token state and pageKey/context/generation/key equality guard every result or error application. Even with unchanged context/key, a cancelled request must not publish a late result or fault. Retain single-flight until the underlying task actually settles, refresh eligibility after invalidation/settlement, then permit explicit retry. Resume observable state updates on the captured UI context. The default View constructor delegates to the injectable overload using a local bounded fake; hosted tests inject deterministic delegates through that overload and exercise the same actual controls. CancelCommand invalidates the request first and then forwards to Toolkit cancellation. Preserve input on Cancel; do not start a replacement load merely because cancellation was requested. No KGySoft/Control reference enters this ViewModel.

Use one owner per error class: the ViewModel observes the local loader's failure/cancellation, checks the captured page/context/key/generation, and sets ErrorText only for a current non-cancellation failure. It never rethrows an already handled or obsolete loader failure. The adapter reportError sink calls ReportBindingError for unexpected boundary failures only; Task 2's independent throwing command proves this sink observes an otherwise unhandled async failure once. A new explicit load clears ErrorText and preserves InputText on failure. No duplicate presenter, and no stale load fault escaping to another context's presenter.

Construct only the control tree/ViewModel in the View constructor. Attach the binding scope once in OnLoad after the UI handle/context exists; repeated Load must not attach again. OnHandleDestroyed detaches/disposes the current scope; after handle recreation, reattach a fresh scope when the already-loaded View is ready, without restarting the ViewModel or operation. Final disposal invalidates the page-owned operation. The scope token prevents old queued callbacks from updating a recreated handle. Include a handle-recreation callback-count assertion in the lifecycle tests.

- [ ] Add `ExplicitCancelSuppressesLateSuccessAndFaultUntilSettlement`: same page/context/key, fake ignores token; test late success and fault separately, no obsolete result/error or second presenter, preserved input, no duplicate dispatch while pending and explicit retry after settlement. Run both modes.
- [ ] Add `IgnoringCancellationCannotOverwriteNewSelectionOrContext`: complete or fault A after moving to B/context 2; assert no A result, A error or stale presenter call, then load B and apply only B. Include a token-respecting fake as a separate cancellation case.
- [ ] Add `ClosedAndReopenedSameRecordRejectsOldCompletion`: close a page while a fake ignores cancellation, reopen the same kind/ID with a new Key, complete the old request, assert the new page/input/result is untouched.
- [ ] Add `TwentyDisposeCyclesDetachLiveSources` and `TwoTrialPagesKeepCommandsAndInputIndependent`. Hold the sources alive; compare subscription/action counts with the starting baseline after each disposal. No GC-timing-only assertion.
- [ ] Add deliberate `BindingNative` and `BindingKGySoft` cases to PageContent's current switch, and catalogue actions/resources in ShellForm. Reuse workspace.Open(kind, 0), existing scope creation, page Key and Lifetime; do not let the current default document case handle a trial key. No new bootstrap/service locator/project is necessary.
- [ ] Connect the catalogue-only Ribbon Load action to the active trial View's page-owned LoadUiCommand. Its page button uses the same projection. Clear the Ribbon reference before closing/replacing a page and on switching to a normal page. Run `SwitchingActiveTrialPageDisconnectsOldRibbonCommand` and assert one load in the intended page, zero in the old page. Avoid assigning text/image from one source to override another unintentionally.
- [ ] On View disposal, disconnect bindings, invalidate/cancel/dispose its ViewModel operation and release local KryptonCommand components; respect the existing PageContent/DI lifetime. This read/projection trial may close during load; it does not weaken the blocked-mutation close policy for real editors.
- [ ] Run focused ViewBindingTests/BindingLifecycleTests and existing Workspace/Shell tests through the Unit wrapper. Manually exercise the two local pages, error/cancel, input preservation and button/Ribbon routing on the recorded Windows desktop.
- [ ] Commit with message `feat: add scoped local binding qualification pages`.

### Task 4: Regress the delivered editor and record the decision

**Files:** Complete `docs/acceptance/evidence/WF-01A.md`; update `docs/ui/WF-01-CATALOGUE.md`, `docs/INDEX.md`, `docs/roadmap/ROADMAP.md`, and dependency notices to match the selected final outcome. Change runtime candidate paths/locks only if removing a rejected candidate. Existing tests are regression oracles, not replacements to simplify.

**Interfaces:** Consumes the same Native/KGySoft fixtures and all WF-BIND cases. Produces a comparison receipt and exactly one ADOPT_BOUNDED / ADOPT_PARTIAL / RETAIN_NATIVE recommendation; source review, local execution, CI and Owner acceptance remain distinct.

- [ ] Verify existing cases unchanged, especially `SavingConcurrentDraftsPromotesOnlyTheActiveTabAndReopensIndependentSnapshots`, `PendingCellSurvivesTabSwitchAndRejectedSavesUntilTargetedDiscard`, `InvalidQuantityStaysVerbatimAndCannotReplaceSavedValues`, `InvalidCalendarDateCannotBeSaved` and `SortedGridCommitsOnlyTheChosenLookupAndKeepsPartialInputUntilCancelled`. The changed shared shell/harness means both ShellTests and ShellDocumentTests require execution.
- [ ] Record a short A/B comparison including complete project-owned command/error/dispatcher/disposal code, adding one field/action, diagnostics and actual staged assembly/dependency size. Record WF-BIND-01..10 per evaluated mode and case as applicable, with original SHA, raw results (including FAIL/BLOCKED/NOT_VERIFIED), and reason for any unexecuted dependent case. Correctness is a prerequisite. A native result is valid; no invented performance score or forced KGySoft win.
- [ ] Decide the retained configuration before final qualification. If RETAIN_NATIVE, preserve the evaluated receipt at its actual SHA, remove candidate dependency/path, KGySoft-only probe/assertions and diagnostic selector, regenerate both locks; if ADOPT_PARTIAL, identify the exact retained KGySoft surfaces and native replacements, remove rejected runtime paths and keep their historical trial evidence. Do not skip or weaken retained contract tests. Keep all applicable shared/native behavior tests and adapt only candidate-specific coverage to the actual final configuration.
- [ ] Run one final locked Release build, complete Unit suite and staged PackageProbe on the actual retained code/lock identity:

```powershell
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory artifacts/WF01A/pkg-final-01
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -ResultsDirectory artifacts/WF01A/unit
pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory artifacts/WF01A/pkg-final-01 -ResultsDirectory artifacts/WF01A/probe
```

Expected: exits 0, nonzero executed tests, zero failures/errors/skips/not-run, source/package identity consistent. Keep results outside the staged package. Any later staged build uses a fresh suffix and its matching PackageProbe path; never delete old evidence to reuse a stage. The changed dependency/harness justifies the whole small client Unit suite; no historical backend suite is needed. Existing CI already runs foundation/validate, inventory, locked-restore and runner/evidence controls; do not rerun unrelated negative controls locally or change the workflow to skip them.

- [ ] Record actual Windows 10/11 build, Framework, DPI, themes and input observed for the trial. Check light/dark and physical button/Ribbon/text/cancel behavior on the available desktop. Existing other scales/IME/Designer gaps stay NOT_VERIFIED unless actually exercised; Designer construction must remain local and credential-free. If a changed package breaks the representative Designer or package launch, report the finding and smallest remedy.
- [ ] Record final-candidate results separately from the evaluated candidate results. A final native/hybrid PASS must not relabel a failed or unexecuted KGySoft case as PASS. No live test may require a removed runtime assembly; all retained behavior must pass on the final configuration. For partial/bounded adoption, state exactly which helper/API/surface is allowed; no automatic migration of DocumentGrid/MasterView or rewrite of their validation. Reuse unaffected results only after the full-delta analysis.
- [ ] Update the catalogue/index/roadmap with the observed result and link raw receipts without committing binaries/logs. Do not relabel WF-01 or synthetic trial evidence as real HTTP/session/recovery qualification. Keep backend increment ordering and historical tested SHAs.
- [ ] Commit with message `docs: record WF-01A binding comparison and qualification`; open the independent implementation PR with actual results, remaining limits and outcome. Wait for required CI/review and the authorization applicable to merge; no release publication is part of this plan.

## Planning-commit verification

This plan/spec addition and index/roadmap links change documentation only. Check relative links, IDs, exact pins, current source seams and WF-01 closeout consistency. Do not add a runtime PASS, change lockfiles, install KGySoft or execute these implementation tasks while fulfilling the Owner's request to prepare and commit the plan.
