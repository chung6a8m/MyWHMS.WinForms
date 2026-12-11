# WF-L10N-01 English/Vietnamese Client UI Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let a Windows user choose Tiếng Việt or English before login, retain the choice between launches, and receive fully translated client-owned UI on the next start without changing business input or losing live edits.

**Architecture:** Keep one bounded, BCL-only language preference per Windows account. Initialize UI culture once before argument diagnostics or optional dependencies, inject the captured active-language context into the shell, and save a pending choice without changing the running process. Keep Vietnamese neutral resources and add exact English satellites after WF-DESIGN-01 establishes resource ownership.

**Tech Stack:** .NET Framework 4.8 (`net48`), Windows x64, pinned Krypton Suite, .NET ResourceManager/satellite assemblies, existing xunit.v3/STA/HTTP-fixture/package harnesses. No new dependency or settings framework.

**Spec:** [Approved WF-L10N-01 and L10N-01..08](../specs/2026-12-11-wf-l10n-01-client-languages.md). Read the [laptop procedure](../../acceptance/WF-L10N-01-LAPTOP.md), [evidence](../../acceptance/evidence/WF-L10N-01.md) and [WF-DESIGN-01 plan](2026-12-11-wf-design-01-designer-resources.md).

## Global Constraints

- This is a documentation-only addition to PR #13, authorized by the Owner on 2026-12-11 (Asia/Bangkok). Implementation and L10N-01..08 are PLANNED / NOT_VERIFIED. The two increment dossiers share this PR; Designer remediation and localization retain separate implementation/evidence boundaries.
- Implement on a recorded current candidate after WF-DESIGN-01 provides standalone application resources and qualified Designer ownership. Main `b5a4226cd01991fd5f2f484ddba7c4b1cb78e601` and planning parent `38fa9169fcaf362f6e1899e4c41d88252c292d8d` have identical product source. Reinspect the actual post-DESIGN base before coding.
- Keep `net48`, x64, exact Krypton `110.26.11.334`, MediatR `12.5.0`, `global.json` and package locks. Use UTF-8 BOM/CRLF per repository rules. Do not broaden dependencies, backend contracts, authentication, printing or updater behavior.
- Support exactly `vi-VN` / `en-US`; default to Vietnamese independently of the Windows display language. Initialize `CurrentUICulture` and `DefaultThreadCurrentUICulture` only. Preserve current `CurrentCulture`, `DefaultThreadCurrentCulture`, explicit editor parsing rules and invariant wire data.
- Selection affects the next start. Add no restart button, live retranslation, tab reconstruction, logout, close request, editor serialization or preference watcher. Normal later exit retains existing dirty/in-flight/uncertain guards.
- Startup preference resolution must remain BCL-only and best-effort. Preserve Program's dependency isolation, `NoInlining` boundaries, invalid-argument exit `64`, probe/error exits and no-window failure behavior in incomplete packages.
- One coordinator owns heavy builds/staging. Reuse one matching stage for both-language observations; retain original tested identities when docs alone change. Full historical backend trials are unnecessary for this client-only delta; broaden only for a concrete affected contract.

## Review Focus

1. A translated file can be absent while ResourceManager returns Vietnamese: inspect exact English compiled resources and the staged satellite; fallback cannot pass L10N-03/04.
2. Setting UI culture after DI/view construction leaves cached captions in the old language: initialize before every resource-consuming path, including ClientBootstrapper's MasterCatalog labels and Program diagnostics.
3. A language selection can accidentally reinterpret `1,25` or recreate dirty tabs: change only the stored next-start token and assert existing editor objects, text, command tuples and wire values.
4. A custom installation has a different server/layout data root: language remains in the Windows-account root, never an installation binary directory or backend preference.
5. Package tests can accidentally read/write the real operator's state or accept a redacted message: inject temp stores for hosted tests; make staged tests read-only, culture-specific and explicit about which language actually ran.
6. The WF-DESIGN-01 pre-localization `en-US` fallback assertion becomes invalid after adding English: update prospective assertions, retain original DES evidence, and use `fr-FR` only for unsupported-culture fallback.

## File and interface map

All new classes/interfaces below are proposed implementation artifacts, not claims that they already exist. Keep the implementation inside the existing host/test projects.

| Action | Path | Responsibility |
| --- | --- | --- |
| Create | `src/MyWHMS.WinForms/Bootstrap/UiLanguagePreferenceStore.cs` | Bounded, allowlisted per-user token read and atomic save; injectable directory |
| Create | `src/MyWHMS.WinForms/Bootstrap/UiLanguageStartup.cs` | BCL-only production path resolution and one-time initialization; small `UiLanguageContext` containing active culture, store and recovery status |
| Modify | `src/MyWHMS.WinForms/Program.cs` | Initialize before StartupOptions.Parse; pass captured context into the existing interactive path |
| Modify | `src/MyWHMS.WinForms/Bootstrap/ClientBootstrapper.cs` | Receive/register the captured context without resolving the real profile from test constructors |
| Create | `src/MyWHMS.WinForms/Views/UiLanguageDialog.cs` | Krypton selection, active/pending labels, Save/Cancel, next-start and write-failure feedback |
| Modify | `src/MyWHMS.WinForms/Views/ShellForm.cs` | Local language command available while logged out; open dialog without changing editor/session lifetime |
| Create | `src/MyWHMS.WinForms/Resources/ApplicationStrings.en-US.resx` | English application/runtime messages after WF-DESIGN-01 migration |
| Create | `src/MyWHMS.WinForms/Views/{ShellStrings,MasterStrings,PurchaseStrings,WarehouseStrings,BindingStrings,DocumentStrings,WorkbenchForm}.en-US.resx` | English counterparts of the seven resource owners; expand brace notation into seven actual files |
| Modify as needed | The corresponding neutral resources and client-owned text consumers in `Views`, `ViewModels`, `Integration` | New language preference messages and source-confirmed text/status omissions; preserve data/wire values |
| Inspect; edit only for a demonstrated need | `src/MyWHMS.WinForms/MyWHMS.WinForms.csproj`, WorkbenchForm Designer/resource metadata | Correct culture inference and resource ownership; SDK culture-resource inclusion should supply satellites without new packages |
| Create | `tests/MyWHMS.Client.Tests/Bootstrap/UiLanguagePreferenceTests.cs` | Store/startup/worker culture/defaults/save failure with temporary directories |
| Create | `tests/MyWHMS.Client.Tests/Bootstrap/ClientLocalizationResourceTests.cs` | Full compiled resource/placeholder/translation contract without fallback |
| Create | `tests/MyWHMS.Client.Tests/Binding/UiLanguageSelectionTests.cs` | Actual pre-login selector and active/pending/editor behavior on STA controls |
| Create | `tests/MyWHMS.Client.Tests/Integration/UiLanguageContractTests.cs` | Existing typed requests and representative editor parsing under both UI cultures |
| Modify | `tests/MyWHMS.Client.Tests/Binding/ShellTests.cs` | Temp-store/context injection in existing RunShell/RunShellAsync factories; preserve existing callers' normal fixture behavior |
| Modify | `tests/MyWHMS.Client.Tests/Packaging/{PackageProbeTests,PackageProbeHarness}.cs` | Exact staged satellite and selected-language diagnostics, bounded bilingual capture and read-only preference observation |
| Update after DES implementation | `tests/MyWHMS.Client.Tests/Bootstrap/ApplicationResourceTests.cs`, `tests/MyWHMS.Client.Tests/Binding/WorkbenchDesignerTests.cs` | Actual English expectations and retained unsupported-culture/Designer assertions |
| Update at qualification | Evidence, roadmap, acceptance, UI/architecture guidance, index and AGENTS.md | Exact implemented scope, translation inventory and actual results |

Build-Client recursively stages output and New-ClientRelease archives its inventory, including culture subdirectories. Existing package path rules support `en-US/MyWHMS.WinForms.resources.dll`. Do not add the satellite to DependencyProbe's root-DLL list or change Onova layout merely to introduce translations. Qualify the actual output; revise the impact plan if a packaging defect is found.

### Task 1: Establish the post-Designer resource and translation contract

**Files:** Resource families and resource consumers above; ClientLocalizationResourceTests.cs; implementation evidence.

**Interfaces:** ResourceManager lookups remain culture-aware; ApplicationText.Get remains the BCL-only accessor from WF-DESIGN-01. Neutral Vietnamese values remain the fallback contract.

- [ ] **Step 1: Record actual prerequisites and inventory.** Confirm the implemented WF-DESIGN resource map and its tested identity. Enumerate every delivered client-owned visible string, owner, caller and translation status, including catalogue/demo pages, current business/admin/support screens, disabled/error states, dialog buttons, column/status labels and accessible names. The planning source has seven neutral resource owners; WF-DESIGN adds ApplicationStrings. Do not freeze old Form key names/counts after legitimate Designer normalization.
- [ ] **Step 2: Define reviewable expected values.** Use consistent business terminology and human review for every English entry. Maintain a small explicit list of intentionally identical identifiers/terms with reasons; equality or the absence of Vietnamese accents is not a translation oracle. Treat server/user-entered values, server-generated export content and OS-owned labels according to the spec's ownership boundary. Audit application-controlled Krypton captions against the pinned API.
- [ ] **Step 3: Add the resource contract tests.** Read the compiled neutral and exact English resource sets using a fresh ResourceManager with parent fallback disabled, and verify the satellite's culture/assembly identity. Require every inventoried text key to be present and nonempty in its owner; preserve argument indices, multiplicity, format/alignment semantics and valid escaped braces. Exercise actual formatting with representative arguments. Do not impose text parity on Designer geometry/type metadata. Assert representative literal English sentences independently of the resource under test.
- [ ] **Step 4: Prove the assertions detect a real omission.** Before adding English, the new completeness test must fail for missing English, not discovery/build error. Later use a disposable resource mutation that removes one required English key and changes a placeholder; confirm the relevant assertion fails, preserve the controlled patch/receipt, then restore and rebuild. Neutral fallback must not conceal either defect.
- [ ] **Step 5: Add translations and migrate confirmed omissions.** Add the eight English resource families, including all ten runtime messages moved by WF-DESIGN and the new preference labels. Translate UI text only: keep resource identifiers, endpoint/permission/status codes, IDs, user input, server/user-owned product names and numeric/date wire data. Client-owned demo fixture text follows the reviewed translation inventory. Designer-owned WorkbenchForm text uses the supported Designer representation; avoid duplicating layout data unless needed for a qualified layout adjustment.
- [ ] **Step 6: Reconcile prior tests.** Change en-US expectations in the DES resource/preview tests to English, retain Vietnamese expectations under vi-VN, and use an unsupported culture such as fr-FR for neutral fallback. Keep historical receipts unchanged. Audit existing tests that assume Vietnamese: make their fixture culture explicit and restore it, so an English OS or newly available English satellite cannot change the asserted language accidentally. Commit the coherent resource contract and translations after review.

### Task 2: Add a bounded preference and early culture initialization

**Files:** UiLanguagePreferenceStore.cs, UiLanguageStartup.cs, Program.cs, ClientBootstrapper.cs, UiLanguagePreferenceTests.cs and the existing test factory.

**Proposed interfaces:**

- `UiLanguagePreferenceStore(string directory)` owns `ui-language.txt` only. `Load(out bool recovered)` returns one canonical token. `TrySave(string cultureName)` reports success only after the final file is committed; unsupported tokens fail without writing.
- `UiLanguageStartup.Initialize()` resolves the real Windows-account root; an internal overload accepting a supplied store supports tests. It returns a small `UiLanguageContext` with an immutable active culture, the store and initial recovery indication. It sets UI culture once; it does not load UI, configuration, DI, updater or backend types.
- Pass that context to the interactive/bootstrapper path through a small explicit overload. Update the existing ShellTests factory to supply a temporary store/context. No test-created bootstrapper may implicitly discover the operator's profile.

- [ ] **Step 1: Test strict, bounded storage.** Cover a missing file, both tokens, unsupported/empty/malformed/oversized/unreadable input and unavailable/nonrooted known-folder result. Limit reads to 64 bytes; accept UTF-8 with optional BOM and at most one final CRLF/LF, and exactly vi-VN/en-US afterward. Missing defaults to vi-VN without recovery warning; invalid/unreadable inputs default nonfatally with a recovery indication. Startup reads only: do not create or repair files.
- [ ] **Step 2: Implement the fixed per-user path.** Use `Environment.GetFolderPath(LocalApplicationData)` plus `MyWHMS.WinForms/ui-language.txt`, after verifying a nonempty rooted folder. Do not route this preference through GetUserDataDirectory's custom-install subdirectory, relative cwd, binary directories, server config or strict layout JSON. If the OS path is unavailable, retain Vietnamese and report preference saving unavailable without preventing startup.
- [ ] **Step 3: Test and implement durable selection.** Save only an allowlisted token through a same-directory temporary file and atomic replace/move. Concurrent saves are last successful explicit write wins. A failed write retains the last valid file and dialog's prior saved pending value; clean only the operation's own temporary file. Test success, cancel/no write and a deterministic I/O failure against a temporary fixture. Never serialize business data or the whole context.
- [ ] **Step 4: Initialize before every text-bearing branch.** Call the BCL-only initializer before StartupOptions.Parse so invalid arguments, probe failures and interactive startup use the selected UI language. Keep all existing NoInlining/error guards and unchanged argument syntax. No command-line, environment-variable or test-only startup override is introduced. A preference failure cannot change exit codes, cause a modal error in noninteractive paths or require Krypton/JSON/DI.
- [ ] **Step 5: Verify culture boundaries and ordering.** Under both choices, assert CurrentUICulture and DefaultThreadCurrentUICulture before resource access/ClientBootstrapper construction; check a new worker thread and awaited continuation. Assert CurrentCulture and DefaultThreadCurrentCulture retain their prior values. Serialize these tests with the existing Desktop collection and save/restore all thread/default fields in finally, including when an assertion fails. Reuse temp roots for hosted controls.
- [ ] **Step 6: Commit the focused bootstrap change.** Keep ClientConfiguration, LayoutStore, UpdateInstallation and business formatting unchanged unless an actual finding requires a separately recorded adjustment.

### Task 3: Expose the local selector and preserve working state

**Files:** UiLanguageDialog.cs, ShellForm.cs, ShellStrings resources, UiLanguageSelectionTests.cs, UiLanguageContractTests.cs and affected resource callers.

**Interfaces:** The dialog receives the captured context. Its active label uses the immutable startup culture; its pending label reads the saved token when the dialog opens. Save writes only through the store. Cancel writes nothing.

- [ ] **Step 1: Add the pre-login command.** Use a local UI preference command in the shell, available with no session.Context and no Administration:Translation permission. Use Krypton controls and the existing DPI/font conventions. Display autonyms Tiếng Việt and English, active and saved next-start values, Save/Cancel and next-start guidance in the running language. No request to Language/List or any backend endpoint occurs.
- [ ] **Step 2: Verify actual selection behavior.** In hosted STA tests, open the real dialog while logged out, save the alternate language and inspect the stored token and confirmation. Current captions/cultures, open tab references, session binding and dirty input stay unchanged. Reopening the dialog reflects the pending choice; selecting the active language cancels the pending difference. Cancel and failed saving preserve the previous pending value. No live watcher is needed for another instance's later choice.
- [ ] **Step 3: Exercise meaningful editor safety.** Use existing shell/document fixtures with an uncommitted grid cell, partial decimal text, unsaved header and active selection/focus. Opening/saving the preference must not commit, normalize or discard the editor's input; the dialog owns focus while open and restores the editor focus/selection on return. Verify normal exit Cancel retains the session, failed Save keeps the editor, and existing in-flight/uncertain blockers remain effective. Use actual existing async-editor fixture patterns; selection must neither dispatch/replay work nor call the close/update path. If focus movement would end a cell edit, preserve its pending text and ownership explicitly rather than replacing the value.
- [ ] **Step 4: Prove format and HTTP invariance.** Run real typed PurchasingDocuments and representative WarehouseDocuments requests through HttpFixture under both UI cultures, using the same domain input. Assert independent expected date/decimal/ID values, including comma input `1,25`, ISO date output, exact small/large decimals and IDs above JavaScript's safe-integer boundary. Exercise the real editor parsing helpers; invalid/partial input remains available and cannot become zero or a rounded value. Assert the existing CurrentCulture is unchanged and no new Accept-Language/backend culture contract is introduced.
- [ ] **Step 5: Audit rendered coverage.** Include shell/menu/Ribbon/tabs, login, catalogue/preview, master editors, purchasing/sales/warehouse grids, administration/translation-editor chrome, reports/output UI, attachments, personal/Todo and updater prompts. Client-owned statuses and known errors need localized labels even if their transport codes are English. Unknown server content follows the existing safe error mapping; this increment does not translate arbitrary business data.
- [ ] **Step 6: Commit the complete local preference UX.** Review the UI/state changes together with tests and translation inventory. Keep global control/binding refactors out unless a concrete defect cannot be fixed locally.

### Task 4: Qualify deployed resources and both diagnostic languages

**Files:** PackageProbeTests.cs, PackageProbeHarness.cs, existing DES tests, laptop/evidence records. Build/release scripts are reference inputs unless output inspection proves a change is needed.

- [ ] **Step 1: Verify satellite deployment.** Require `en-US/MyWHMS.WinForms.resources.dll` in the actual fresh stage and output inventory; verify culture, matching application identity and required English resources from that deployed file. After stage/inventory preflight, verify the SHA-256 of the exact bytes read, inspect them via `Assembly.Load(byte[])` or equivalently isolated manifest/resource reading, and assert required resource names, independent English values and placeholder contracts. Do not use `Assembly.LoadFrom`, a test-output satellite or ResourceManager fallback as staged-byte proof. Check the release archive inventory carries the same relative file. Require ui-language.txt absent from stage/archive; extend the existing user-state filename assertion. Keep neutral resources embedded in the executable and preserve root assembly requirements.
- [ ] **Step 2: Extend exact safe diagnostics.** Add only the three reviewed English counterparts of InvalidArguments, ProbeFailure and StartupFailure to PackageProbeHarness.BoundedCapture.SafeDiagnosticMessages. Keep exact matching, capture bounds, sentinel/redaction checks, timeouts and no-window assertions. Expected text in assertions is an independent literal contract, not a second lookup through the resource being tested.
- [ ] **Step 3: Keep process tests read-only.** Read the current saved token for the expected diagnostic language, record it at each invocation and detect/report a concurrent preference change. Never mutate the operator's preference from the automated harness or assume a child LOCALAPPDATA override isolates the Framework known folder. Unit/hosted tests use supplied temporary directories; real two-language process checks use the operator's intentional UI selection and normal restart.
- [ ] **Step 4: Test incomplete and degraded packages.** Retain invalid arguments => 64, valid probe failure => nonzero and no modal window with a disposable clone missing Krypton. With an intentionally removed English satellite, the specific stage/resource assertion must fail even if neutral diagnostic fallback remains usable or the test runner has its own valid English satellite. Use a disposable clone and a coherent test-only inventory or directly invoke the same content assertion on the clone so the negative control reaches the assertion; a generic stale-hash/inventory rejection alone is insufficient. Never weaken a missing-resource failure into English PASS; preserve original stages and failure receipts.
- [ ] **Step 5: Qualify the localized Designer before the final stage.** Perform at least two dirty Save/close/reopen cycles after both language resource sets exist, using the laptop procedure: one in `(Default)` and one in `en-US`, editing a harmless localizable property in each and proving it persists in the intended language without changing the other language's value or erasing an override. Record selected Designer Language, per-cycle resource/code diffs and review neutral/English resources, layout changes, font/DPI and cleanup semantically. Restore trial-only changes before final qualification; if that changes inputs, recheck the affected final source. Preserve ApplicationStrings in both languages and finalize the resulting clean/dirty source identity.
- [ ] **Step 6: Run one coherent Windows build and the focused checks below.** Check successful completion after each command. Suites must discover/execute positive counts with zero failures/skips/errors; stale input refusal and zero discovery are not success. Record each case and actual culture independently. A clean CI account usually exercises Vietnamese process diagnostics; it does not establish English process execution.

The following are planned implementation commands. Use a fresh short package path, keep results outside it and do not rerun Build-Client between the two language observations unless inputs change.

```powershell
$wfL10nTrial = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$wfL10nStage = "artifacts/WFL01/pkg-$wfL10nTrial"
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory $wfL10nStage
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Bootstrap.UiLanguagePreferenceTests.*' -ResultsDirectory artifacts/WFL01/prefs
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Bootstrap.ClientLocalizationResourceTests.*' -ResultsDirectory artifacts/WFL01/res
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.UiLanguageSelectionTests.*' -ResultsDirectory artifacts/WFL01/ui
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Integration.UiLanguageContractTests.*' -ResultsDirectory artifacts/WFL01/wire
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Bootstrap.ApplicationResourceTests.*' -ResultsDirectory artifacts/WFL01/appres
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.WorkbenchDesignerTests.*' -ResultsDirectory artifacts/WFL01/des
pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory $wfL10nStage -ResultsDirectory artifacts/WFL01/pkg-vi
```

The final command above requires the operator's selected Vietnamese preference. Follow the [laptop procedure](../../acceptance/WF-L10N-01-LAPTOP.md): launch that stage, select English, exit normally and reopen. Then run PackageProbe with the same PackageDirectory and ResultsDirectory `artifacts/WFL01/pkg-en`. Return to Vietnamese through the UI and verify the reverse restart. Directory names alone are not proof of culture; the run's observed preference/diagnostic must match. If the operator's initial choice differs, record the actual order and language explicitly.

- [ ] **Step 7: Reconcile the staged layout evidence.** Confirm the language round trip used the post-save build from Steps 5/6. If later layout correction changes inputs, rebuild into a fresh stage and repeat affected resource/preview/package checks. Observe representative long-label/error/grid layouts and keyboard/accessibility behavior in both palettes and recorded DPI without changing central font rules.

### Task 5: Record evidence and prepare the implementation review

**Files:** WF-L10N-01 evidence and the synchronized index, roadmap, acceptance, architecture/UI and AGENTS guidance; link the relevant WF-DESIGN result without replacing its historical receipt.

- [ ] **Step 1: Complete L10N-01..08.** Record resource inventory/review, actual tested SHA and dirty patch/digest, selected/active culture, Windows/Framework/VS/DPI, build/input hashes, satellite/package identities, command/test counts and raw receipt links. Keep untouched backend evidence at its original source pairing; do not relabel it as bilingual execution.
- [ ] **Step 2: Review the full candidate delta.** Check every translation owner and any new user-facing literal, interaction/format invariants and both real-process diagnostic languages. Preserve failed controls and NOT_VERIFIED environments. Changes to shared UI/harness or transport require the corresponding affected regression; no broad run merely to inflate coverage.
- [ ] **Step 3: Run configured CI and independent review.** Client CI currently runs Windows net48 foundation plus validate for every PR, including docs-only PRs. A successful planning run is not localization implementation evidence. Fix findings and requalify affected inputs; record PR run/attempt and exact head separately from laptop execution.
- [ ] **Step 4: Prepare bounded acceptance.** Owner acceptance and any merge/main CI follow their own authorization. Close only delivered L10N cases with observed results; preserve the separate Designer outcome and all unrelated open platform/product gates.

## Failure and recovery boundaries

A preference read failure selects Vietnamese without rewriting the file. A write failure leaves the prior saved choice and running session usable. Missing English resources fail completeness/deployment qualification; a runtime neutral fallback is a degraded recovery result. Restore only task-owned controlled mutations and preserve their evidence. Keep the old client preference compatible across installation slots; do not store it in release binaries or add a new updater/rollback mechanism.
