# WF-01A — KGySoft View Binding Qualification

Date: 2026-12-10 (Asia/Bangkok). Status: **PLANNED / NOT_VERIFIED**. The Owner approved a bounded KGySoft evaluation and requested an implementation plan committed after WF-01. This document records that scope; it does not record implementation, package adoption, runtime acceptance or merge/release authorization.

**Goal:** Determine whether KGySoft.CoreLibraries **10.5.1** reduces the View binding code MyWHMS must maintain while preserving the behavior of WinForms/Krypton and CommunityToolkit.Mvvm.

**Implementation plan:** [WF-01A tasks](../plans/2026-12-10-wf-01a-kgysoft-binding.md).

## 1. Baseline and ordering

Planning base: `dc89a35b4f6659b6644b4ffc3b3d7a928bc3ddc4` on `main`, the documentation closeout after WF-01. The runtime-tested merge is **`e316f552b3f177e790ff1ef076791e3045c08c14`**, with [main run 48588751849](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48588751849). Preserve those distinct identities and the earlier receipts in [WF-01 evidence](../../acceptance/evidence/WF-01.md).

- WF-01 stays **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**. WF-01A is a new follow-up, not a reopened closeout.
- WF-02 remains the next backend/business integration increment. This local trial adds no dependency on a running backend and does not block transport work that does not consume a new binding contract.
- G-FOUNDATION, G-WORKBENCH, G-EDITOR and G-RECOVERY remain OPEN. Existing desktop/DPI/IME/Designer gaps retain their recorded status; this trial qualifies only its declared assertions.

Read [Owner decisions](../../decisions/OWNER_DECISIONS.md), [client design](2026-12-10-client-design.md), [architecture](../../architecture/CLIENT_ARCHITECTURE.md), [control policy](../../ui/UI_CONTROL_POLICY.md), [recovery](../../engineering/RECOVERY_CONTRACT.md) and [testing policy](../../engineering/TESTING_CI_POLICY.md).

### Existing code to reuse

| Existing path, relative to repository root | Relevant behavior |
| --- | --- |
| `src/MyWHMS.WinForms/Views/WorkbenchForm.cs` | Native Text binding and explicit standard ICommand Click/CanExecuteChanged/cleanup example. Preserve this Designer preview as a baseline. |
| `src/MyWHMS.WinForms/Views/ShellForm.cs` | `SaveActive`, `UpdateCommands` and Ctrl+S form one synchronous active-editor save route. |
| `src/MyWHMS.WinForms/Views/PageContent.cs` | One scoped View/control tree per page; forwards the same save action to document/master editors. |
| `src/MyWHMS.WinForms/ViewModels/Workspace.cs` | `PageSession.Key`, `Lifetime`, `Blocked`, synchronous `IEditor.TrySave`, immutable workspace context and close guards. |
| `src/MyWHMS.WinForms/Views/DocumentGrid.cs` | Pending input, inline lookup and line identity already implemented; use as regression coverage. |
| `tests/MyWHMS.Client.Tests/Binding/ShellTests.cs` | Real STA shell/message loop and nonparallel Desktop collection; current `RunShell` callback is synchronous. |

There is **no reusable command binder or UI dispatcher** in this baseline. Any new helper is a small trial deliverable, not infrastructure already qualified by WF-01.

## 2. Scope and fixed constraints

- Application target `net48`; Windows 10/11 x64. Keep C# 12, SDK `10.0.116` and `global.json` unchanged. A missing SDK is an environment issue, not permission to change the toolchain during this trial.
- Keep all five Krypton packages at `110.26.11.334`, CommunityToolkit.Mvvm at `8.4.2`, FluentValidation at `11.12.0`, MediatR at `12.5.0`, and the existing xunit.v3.mtp-off `4.0.4` runner. The only new candidate dependency is exactly `KGySoft.CoreLibraries` `10.5.1`.
- Preserve Krypton-first controls, existing shared theme/font/DPI conventions, Vietnamese resources and per-page disposal. No new executable, project, generic form generator, vendor patch or alternate control suite.
- CommunityToolkit owns observable state, `CanExecute`, async execution and cancellation. KGySoft types stay inside View-side binding implementation. FluentValidation remains the rule system; no second validation or model-base hierarchy.
- Sample input, results and errors stay in RAM. No HTTP, SQL, credentials, disk drafts, operation journals, persistence of binding mode or production data.
- Keep `ShellForm.SaveActive`, `IEditor.TrySave`, document promotion and `CloseGuard` behavior. Do not convert real sample Save into async work or add a competing save path to evaluate a binding library.
- Do not rewrite `DocumentGrid`, master selection, all existing Views, or the WF-00 Designer preview. Existing numeric/date/lookup cases are required regression coverage, not targets for generic two-way conversion.

## 3. Fair comparison and delivery surface

Build **one small internal View binding contract with two implementations**:

| Native reference | KGySoft candidate |
| --- | --- |
| Native `DataBindings`, typed event handlers and deterministic unsubscribe, allowed to use the same small shared helpers. | `CommandBindingsCollection`, named property binding and disposable event subscriptions where they fit. |

Use the same local ViewModel, commands, actual Krypton controls, input data, dispatcher, error policy, lifetime guards and tests for both. Do not compare a reusable KGySoft adapter with deliberately duplicated native handlers. Do not claim the candidate eliminates application-specific async/validation/lifetime responsibilities.

Add two clearly marked **local qualification pages** to the existing catalogue: `BindingNative` and `BindingKGySoft`. They share one `BindingPreviewView` and separate per-page ViewModels. Existing `PageContent`/DI scopes and `PageSession.Lifetime` own both. Each is a read/projection sample, not an `IEditor`; the normal Save command remains unavailable on these pages.

Add one catalogue-only Ribbon action for the active qualification page's Load command, a matching page button and a Cancel button. Use one page-owned `KryptonCommand` projection for Load, with the same Toolkit command behind it. Switching away disconnects the Ribbon from the old page; switching back reconnects exactly once. Existing Save and keyboard shortcuts retain their behavior. Compare both modes in this diagnostic catalogue only; do not add a user preference or a product-wide engine selector.

## 4. Binding and command contract

The implementation plan fixes the small helper signatures. Their required behavior is:

1. **Text binding:** initial model value wins; string edits flow both ways without trimming, parsing or normalization. Use `nameof` for names controlled by the project. Bind a given target property once. Model changes consumed by native `DataBindings` occur on the UI thread.
2. **Property projection:** named PropertyChanged updates apply to the intended label. Empty/null all-properties notifications must be handled by the project adapter or recorded as an unsupported candidate outcome; never silently pass a stale UI. Replacing a source requires disposing its old lease first.
3. **Command:** initialize Enabled, observe `CanExecuteChanged`, refresh after parameter changes and recheck `CanExecute` immediately before invoking with the same freshly read parameter. Enabled is a projection of the Toolkit command, not another business state store.
4. **Async:** await `IAsyncRelayCommand.ExecuteAsync` in a boundary that observes errors/cancellation. The preview ViewModel handles local Load failures/cancellation and presents an error only after its ownership/generation check; handled or stale failures do not escape to a second presenter. The adapter error sink observes unexpected binding/execution errors outside that operation policy. Do not pass an unobserved async lambda into a KGySoft `Action` overload. Prevent a second dispatch while the shared command is running. Retry is an explicit user action.
5. **Thread/lifetime:** create controls in the View constructor and attach bindings once at a handle-ready Load stage. On handle destruction, detach the binding scope and invalidate queued UI callbacks; reattach a fresh scope after handle recreation without restarting the ViewModel or its operation. Post updates without blocking the UI, rechecking lifetime and disposal when delivered. A KGySoft synchronized property binding alone does not marshal every command, list or control update.
6. **Ownership:** each local request carries the page Key, synthetic context, selected key and generation. Selection/context change and explicit Cancel invalidate the active request before requesting cancellation. Before applying either a success or a fault, also check the captured operation token and live page lifetime; a fake that ignores cancellation must not publish either outcome, even if page/context/key have not changed. Do not release the single-flight guard until the actual command task settles. A reopened page with the same logical record has a new lifetime/Key.
7. **Disposal:** detach handlers, dispose KGySoft bindings and native bindings, disconnect Ribbon projection and cancel the page-owned operation. Shared commands must not be cancelled merely because one visual source is unbound. Report an async failure once; suppress obsolete View callbacks after disposal.

The local preview exposes an editable string, selected fixture key (`A`/`B`), result and error text, plus reset/load/cancel commands. A delegate returning `Task<string>` provides deterministic completion, failure and cancellation in tests. A bounded local delay is sufficient for manual inspection. Selecting another fixture key invalidates the pending generation; it never changes business editor state. Explicit Cancel preserves input, suppresses the cancelled request's later success/fault and permits a new explicit load only after the old task settles. Selection/context changes and Cancel refresh command eligibility; handle recreation projects the current state without restarting a request.

## 5. Acceptance matrix

All new cases begin **NOT_VERIFIED**. Run the same relevant assertions for Native and KGySoft, including actual controls and the shared shell.

| Case | Observable result | Existing requirement or boundary |
| --- | --- | --- |
| WF-BIND-01 | Initial text is not overwritten; Vietnamese strings, `1,` and whitespace survive both directions; named and global notifications produce a defined result without a feedback loop. | WF-EDIT-06; string binding only |
| WF-BIND-02 | One command drives page button and catalogue Ribbon action; disabled/reenabled state, parameter changes and switching active pages are correct; an ineligible direct invocation does not execute. | WF-EDIT-03/08 |
| WF-BIND-03 | Pending async operation keeps UI responsive, rejects duplicate invocation, observes one failure, retains input and permits explicit retry. | Synthetic subset of WF-EDIT-08 and WF-REC-01 |
| WF-BIND-04 | Cancellation is requested; a fake that ignores cancellation cannot apply a result or present an error after explicit Cancel (unchanged page/context/key), selection/context change or close/reopen with the same record ID. Test late success and late fault; no duplicate load until settlement, then explicit retry works. | Synthetic ownership check; no G-API/recovery claim |
| WF-BIND-05 | Worker-thread command notification is marshalled; callback queued before disposal performs no control write afterward. No `.Wait`, `.Result` or modern-only `Control.InvokeAsync`. | WF-UI-10 |
| WF-BIND-06 | Across 20 open/bind/close cycles, keeping sources alive, subscriptions return to baseline and reopening produces one callback/action per event. Two pages stay isolated. | WF-UI-08/10, WF-EDIT-03 |
| WF-BIND-07 | Existing real-shell concurrent-draft save/ID promotion and pending `1,`/unselected `SP02` scenarios still pass, along with date, exact decimal and sorted lookup cases. | Existing WF-EDIT-02..08 regressions; no grid rewrite |
| WF-BIND-08 | Exact locked graph builds; the selected compatible KGySoft asset loads from staged output; old and new catalogue paths launch on the recorded runtime. Record actual assembly/file/informational versions rather than equating them with NuGet version. | Affected WF-BASE-01..03/05/08 |
| WF-BIND-09 | A Task-returning STA test callback is awaited; exceptions after await fail the test; a deterministic timeout of a still-pending async callback closes/disposes the responsive fixture, exits its STA message loop and observes thread exit before returning failure; old shell consumers still pass. A blocked UI thread is a bounded harness failure, not a cleanup PASS. | Harness qualification, if extended |
| WF-BIND-10 | A comparison records all project-owned glue, diagnostics, runtime files and the selected outcome with exact evidence identities. No automatic project-wide adoption. | Decision deliverable |

For lifetime assertions prefer deterministic subscription/callback counts; GC/WeakReference timing alone is not the oracle. At least one late-response fake must deliberately ignore its token. Preserve underlying input and error state on failure; a disabled button is not evidence that direct command dispatch is guarded.

## 6. Evidence and adoption decision

Future implementation records impact and results in `docs/acceptance/evidence/WF-01A.md`, using the existing [receipt template](../../acceptance/IMPACT_EVIDENCE_TEMPLATE.md). Record candidate/tested SHA, mode, package-lock/build identity, actual command and test counts, OS/Framework/DPI, hosted versus physical interaction, and original SHA/full-delta rationale for any reused result.

New package, shared binding and async-harness changes require affected execution on the candidate. Use existing build, Unit and PackageProbe scripts and the existing `foundation`/`validate` CI jobs. Do not invent a docs-only CI classifier, a second runner or a backend test requirement. Windows Server CI does not establish Windows 10/11 physical keyboard/IME/Designer qualification. The planning commit itself needs documentation consistency checks only and creates no runtime receipt.

Decide after correctness checks, in the same bounded implementation PR:

- **ADOPT_BOUNDED:** the candidate passes the required comparison and removes identifiable project-owned binding/lifetime code without increasing special cases. Name the exact allowed API/surfaces.
- **ADOPT_PARTIAL:** only event lifetime or selected property projections help; retain native command execution or ordinary binding as appropriate. Name the exact retained KGySoft surfaces and native replacements, remove rejected runtime paths, and execute the applicable contract/regression checks against the actual final hybrid configuration.
- **RETAIN_NATIVE:** the extra dependency/glue is not justified, correctness fails, or required evidence is unavailable. Keep the result and return runtime defaults to the accepted native baseline.

Record each applicable case separately for Native and the evaluated KGySoft configuration (actual tested SHA, PASS/FAIL/BLOCKED/NOT_VERIFIED and raw receipt). Stop a candidate path at an unresolvable package/runtime or behavior failure; downstream cases not executed stay NOT_VERIFIED with their dependency reason. A finding may be fixed once within this scope; unresolved vendor/API limitations are a valid reason to retain native. Do not patch upstream, relax assertions, skip failed tests to obtain a green trial, or expand the trial into another framework to force adoption. A selected reusable helper can remain available for later features, but migrating existing business Views requires an explicit affected-surface change. A negative result removes the runtime KGySoft dependency/candidate path before merge; retain a reviewed comparison receipt at the evaluated SHA, including any failures or gaps. Rebuild/verify the actual final native/hybrid/bounded candidate with its final locks; final tests cover all retained behavior, not removed candidate paths. Keep evaluation and final-candidate results separate; a final native PASS is not a KGySoft PASS.

Measure concrete maintainability: complete adapter/cleanup/error/dispatch code, adding one field or command source, diagnostic quality for an invalid property name, and actual staged runtime DLL size/dependency delta. No arbitrary weighted score or speed claim. Startup/memory benchmarking is optional only when a concrete resource concern remains; nupkg size is not deployed assembly size.

## 7. Source references and implementation cautions

- [KGySoft.CoreLibraries 10.5.1 package](https://www.nuget.org/packages/KGySoft.CoreLibraries/10.5.1); [release](https://github.com/koszeggy/KGySoft.CoreLibraries/releases/tag/v10.5.1); source commit `b156e3056ae0e90b936ec9160f61adf50f7c03aa`.
- [CommandBindingsCollection at v10.5.1](https://github.com/koszeggy/KGySoft.CoreLibraries/blob/v10.5.1/KGySoft.CoreLibraries/ComponentModel/_Command/CommandBindingsCollection.cs) includes two-way and synchronized property binding. [Command implementation](https://github.com/koszeggy/KGySoft.CoreLibraries/blob/v10.5.1/KGySoft.CoreLibraries/ComponentModel/_Command/_Extensions/Command.cs) captures the current synchronization context and filters property names; qualify global-refresh behavior explicitly.
- [Demo MainForm](https://github.com/koszeggy/KGySoft.ComponentModelDemo/blob/28b5ecdacddb45ebda6935e329cfe1125c5d6652/KGySoft.ComponentModelDemo/ViewWinForms/Forms/MainForm.cs) combines native binding and KGySoft. Its ViewModel uses KGySoft commands; its WPF adapter is not the required CommunityToolkit-to-WinForms adapter.
- [Krypton source mapping](../../references/KRYPTON_REFERENCES.md): inspect `KryptonCommand`, button and Ribbon command properties at the package-matched source, not current upstream head. Standard Toolkit ICommand, KGySoft ICommand and KryptonCommand are different contracts.
- [Microsoft async commands](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/asyncrelaycommand) and [CanExecute/async exception guidance](https://learn.microsoft.com/en-us/dotnet/communitytoolkit/mvvm/generators/relaycommand).
- [KGySoft license](https://www.nuget.org/packages/KGySoft.CoreLibraries/10.5.1/License): record actual terms/notices. Prefer package APIs; any reused demo source needs source attribution and marked changes. Do not copy upstream instruction files.
