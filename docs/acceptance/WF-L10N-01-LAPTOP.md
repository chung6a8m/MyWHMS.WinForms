# WF-L10N-01 laptop qualification — English/Vietnamese client

Status: **MERGED / OWNER_ACCEPTED / CLOSED (bounded runtime scope); remaining qualification OPEN**. F15-01 (English Designer) is BLOCKED, Owner-deferred, and tracked in [issue #16](https://github.com/chung6a8m/MyWHMS.WinForms/issues/16). The procedure remains applicable to qualification of outstanding assertions; this closeout does not waive their requirements. Use the WF-L10N-01 implementation candidate after the accepted [WF-DESIGN-01 dependency](../superpowers/specs/2026-12-11-wf-design-01-designer-resources.md). Record results in [WF-L10N-01 evidence](evidence/WF-L10N-01.md).

## 1. Candidate, account and environment

Use one stable implementation checkout, preferably at a short path, and record SHA plus clean/dirty status. Record the completed WF-DESIGN-01 prerequisite and any full delta affecting its evidence. The focused test classes are listed below; zero discovery is a failure.

Record Windows edition/build, x64 architecture, Framework release/runtime, actual SDK/MSBuild/compiler, package-lock identities, current OS regional format, current UI culture, palette, display scale and monitor arrangement. Use current `global.json` and package pins. Visual Studio Designer qualification remains a separate observation if resources/layout require a new Designer run.

Prefer a disposable Windows account for default/recovery/isolation scenarios. The language file is `%LOCALAPPDATA%\MyWHMS.WinForms\ui-language.txt`, shared across that account's installations. Do not redirect it by setting a child `LOCALAPPDATA` variable or invent a CLI override. If using the real account, preserve the exact original file/absence and restore only that file after the trial; do not delete the user-data directory or existing settings, logs or business data.

Use the local catalogue for dirty-editor scenarios and the existing hosted test fixtures for permission-bound surfaces and in-flight/uncertain operations. If an actual protected screen needs a disposable authorized backend fixture for visual inspection, record its exact pairing and narrow use; do not use production records or rerun the whole backend suite solely for language selection.

Initialize unique short output paths in PowerShell from the repository root:

```powershell
$languageTrialId = [Guid]::NewGuid().ToString('N').Substring(0, 8)
$languageEvidence = "artifacts/WFL01/$languageTrialId"
$languagePackage = "artifacts/WFL01/pkg-$languageTrialId"
New-Item -ItemType Directory -Path $languageEvidence | Out-Null
git rev-parse HEAD | Set-Content "$languageEvidence/source-sha.txt"
git status --short | Set-Content "$languageEvidence/source-status.txt"
```

## 2. Build and focused verification

Before staging, qualify the new English Form resource in the intended Visual Studio Designer: perform at least two dirty Save/close/reopen cycles using the [WF-DESIGN procedure](WF-DESIGN-01-LAPTOP.md): one with Designer Language `(Default)` and one with `en-US`. In each mode change a harmless localizable property, Save, close/reopen in that language and verify the intended value persists. Switch language and verify the other value/override remains intact. Capture the selected language, per-cycle source/resource diffs and observations. Restore any trial-only values through the reviewed workflow before final qualification. Verify English captions, both application resource sets, font/DPI, collection semantics and cleanup. Review any normalization and record the final clean/dirty source identity. Earlier neutral-only Designer evidence cannot qualify this new variant.

Build that post-save source into one fresh stage and use it throughout the language round trip. Make no further source/Designer edits during the round trip. If a correction changes inputs, rebuild into a new stage and repeat the affected checks with its new identity:

```powershell
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory $languagePackage
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Bootstrap.UiLanguagePreferenceTests.*' -ResultsDirectory "$languageEvidence/pref"
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Bootstrap.ClientLocalizationResourceTests.*' -ResultsDirectory "$languageEvidence/res"
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.UiLanguageSelectionTests.*' -ResultsDirectory "$languageEvidence/ui"
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Integration.UiLanguageContractTests.*' -ResultsDirectory "$languageEvidence/wire"
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Bootstrap.ApplicationResourceTests.*' -ResultsDirectory "$languageEvidence/appres"
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -Method 'MyWHMS.Client.Tests.Binding.WorkbenchDesignerTests.*' -ResultsDirectory "$languageEvidence/des"
```

Require success before proceeding. Keep all receipts/XML and their discovered/executed counts. The wrapper rejects stale inputs, skipped/not-run cases and zero discovery. The preference suite uses temporary injected directories; it must not alter the real Windows user's token. Culture-changing tests restore their original state.

Inspect the stage and package manifest for `en-US/MyWHMS.WinForms.resources.dll`, its digest/assembly identity and all current resource owners. Inspect the exact hash-verified staged satellite bytes using the isolated manifest/resource check defined in the plan; a same-identity satellite in test output is not evidence for this stage. Verify real English resource-set membership with fallback disabled and independent expected English phrases/placeholders. Do not report full translation coverage from nonempty fallback values or a fixed historic count of 566 entries.

Record review of the English translation inventory, intentional unchanged proper-name/code exceptions, required mnemonics and accessibility text. Missing-key/satellite negative controls use disposable clones, retain expected failures, and leave the valid stage untouched. For the missing-satellite control, demonstrate failure at the specific staged-content assertion even with a valid test-output satellite available; an unrelated manifest/hash preflight failure is not sufficient. The candidate's unsupported-culture fallback check must use a culture other than the now-supported `en-US`.

## 3. Initial Vietnamese session

In the isolated account, start with no language file, or select Tiếng Việt through the implemented UI and complete a normal close/restart before recording this phase. Start the staged executable outside Visual Studio. Confirm the active UI is Vietnamese and the local language command is available before login.

Open the command and record active/saved values and the two choices. It must work without server language records, administrator permission or a backend request. Cancel a changed selection and confirm the saved preference stays unchanged.

With the effective preference stable at `vi-VN`, run the existing package suite against the same stage:

```powershell
pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory $languagePackage -ResultsDirectory "$languageEvidence/pp-vi"
```

The package tests read the existing token only. Retain the invocation's effective culture, diagnostic text evidence, no-window/exit assertions and missing-dependency control. They must not change user preferences to manufacture another culture result.

## 4. Save English while work is open

Open two independent local catalogue documents. Enter distinct text and a partially typed decimal such as `1,` in one; leave a dirty edit in the other. Record selected tab/cell, focus and exact pending values. Avoid storing real business payloads in the evidence.

Choose English and Save the local preference. Confirm **active = Tiếng Việt**, **next start = English**, a successful pending-state message, and no immediate translation, recreation, close, refresh or backend call. Verify both editors and pending input are unchanged, and that returning from the dialog restores the expected editor focus/selection. Open another ordinary dialog in this process; it should still use Vietnamese.

Attempt normal application close, choose Cancel at the dirty prompt, and confirm the application and both edits remain usable. The persisted English preference remains pending. Do not claim that cancelling application close cancels an already saved preference.

Review hosted evidence that saving a preference during an in-flight or unresolved operation leaves its original identity/state intact and that normal close remains blocked. If a live UI fixture is available, observe the same behavior without starting an unnecessary business mutation. An unavailable live condition remains explicit; a language selection cannot bypass the guard.

Resolve the local catalogue edits through normal Save/Discard as appropriate, then close normally. Saving sample data only in RAM does not imply it survives restart; only the language preference is expected to persist. Do not force-kill the process to make the language apply.

## 5. English restart and staged diagnostics

Launch the same staged executable again. Confirm active and saved preference are both English before login, with genuinely English Shell, session dialog, common commands and diagnostics. Opening **Language / Server translations** must still mean backend administration; it must not become the local preference selector.

Record the following representative English surfaces, using hosted fixtures or the declared disposable backend only where needed:

| Surface | Observe |
| --- | --- |
| Shell, navigation and session | Ribbon/menu/tab text, language active/pending labels, pre-login prompts and common status/error text. |
| Masters and documents | Field/column captions, lookup entries owned by the UI, validation, Save/Discard/Cancel and recovery instructions. |
| Warehouse/reporting/admin/support | Current delivered action captions, client-owned output headings and accessibility names; server/user data stays unchanged. |
| Preview and local catalogues | Designer captions/collections, binding-trial instructions, Reset behavior and sample-only text. |

Check English at the minimum usable window size, normal size, both supported palettes and the display scales actually available. Verify long captions wrap or fit, required actions remain reachable, Tab/focus order is usable and the central body font/DPI policy is preserved. Record unavailable OS/scale/mixed-monitor conditions as NOT_VERIFIED.

Include used Krypton-owned message-box/navigation captions in the language review; record native OS-owned labels separately. Verify the staged preview agrees with the English Form resource qualified before the build, and link its dirty Designer Save/reopen evidence. Do not edit that resource during this staged round trip.

English date/number hints must still describe the real entry rules, such as `dd/MM/yyyy` and comma decimals where required. Check exact valid amount/date/ID cases and partial input; compare the focused typed HTTP fixture evidence under both UI languages. Do not infer that English permits US decimal/date entry when the editor contract remains Vietnamese.

With the persisted token stable at `en-US`, repeat PackageProbe without rebuilding:

```powershell
pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory $languagePackage -ResultsDirectory "$languageEvidence/pp-en"
```

Require exact trusted English messages for invalid arguments/probe failures, correct `64`/nonzero exit behavior, no modal window and safe incomplete-dependency behavior. Keep bounded/redacted captures. A VI-only prior CI run cannot be renamed English process evidence.

## 6. Return to Vietnamese and preference recovery

In the English process, choose Tiếng Việt and Save. Confirm active English/pending Tiếng Việt, unchanged open editor state and English dialogs for the remainder of that process. Complete a normal close and reopen. Confirm active Vietnamese, persisted `vi-VN`, and the expected client UI/number/date behavior.

```powershell
pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory $languagePackage -ResultsDirectory "$languageEvidence/pp-vi-return"
```

Record the complete VI→EN→VI sequence with process boundaries, effective cultures and the same candidate/package identity. Reusing the package is intentional; each invocation has its own receipt and runtime preference snapshot.

Use temporary unit fixtures for the bounded file grammar, malformed UTF-8, excess size, unsupported token, extra lines, unreadable path and failed atomic write. Require missing input to default to `vi-VN`; invalid/unreadable input defaults safely with a nonfatal recovery indication; write failure keeps the old saved/pending value. Startup error paths must keep their original exit/window contracts.

In the disposable Windows account, also observe one invalid-preference startup and an actual save failure where feasible; preserve/restore only the owned token. If a condition cannot be produced safely, keep its automated result and mark the actual-desktop observation NOT_VERIFIED. Verify independent preferences with a second isolated Windows account when available; do not claim multi-user isolation from two directories alone.

## 7. Evidence, restoration and closeout

Restore the original language file or original absence after the trial when the account was not disposable. Restore any separately changed local configuration without touching other state. Keep the candidate and evidence outputs; do not delete earlier failed receipts.

The receipt includes actual source SHA and clean/dirty delta, completed dependency identity, build ID/input digest, executable and English satellite hashes, package manifest/digest, lock/toolchain/OS details, regional format and UI culture for each process, commands/exit codes/test counts, per-phase runtime preference state, screenshots/observations, translation review and remaining limits. Record any backend fixture independently; language-only HTTP fixture tests require no live backend identity.

| Case | Result to record |
| --- | --- |
| L10N-01 | Pre-login/ordinary-user access and independence from backend administration. |
| L10N-02 | Active/pending, Save/Cancel/write failure and fixed process language. |
| L10N-03 | Full candidate translation inventory, genuine English content and placeholder/accessibility review. |
| L10N-04 | Actual satellite and VI/EN staged diagnostics with exit/no-window/incomplete-dependency evidence. |
| L10N-05 | VI→EN→VI restarts, recovery defaults and separately observed user isolation. |
| L10N-06 | Pending editor text and operation/close-guard preservation. |
| L10N-07 | Exact numeric/date/ID interpretation and typed HTTP body comparison. |
| L10N-08 | Language-specific visual/accessibility observations plus exact provenance and CI boundaries. |

Use PASS / FAIL / BLOCKED / NOT_VERIFIED per assertion. Attach/link a bounded archive with its digest. Keep actual GUI observations, automated fixtures, PR CI, merge/main CI and Owner acceptance separate. Preserve older WF-DESIGN-01 fallback results at their original resources/SHA; new English resources require their updated assertions. No whole-product gate or production release follows from this procedure.
