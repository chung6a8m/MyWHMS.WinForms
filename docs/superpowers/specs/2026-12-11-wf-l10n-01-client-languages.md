# WF-L10N-01 — English and Vietnamese client UI

Date: 2026-12-11 (Asia/Bangkok). Design: **OWNER_APPROVED** through the Owner's acceptance of the client-language proposal and request to add its documentation to PR #13. Implementation: **PLANNED**. L10N-01..08: **NOT_VERIFIED**. The documentation does not implement a selector, translations or startup preferences.

Source review baseline: `b5a4226cd01991fd5f2f484ddba7c4b1cb78e601`; documentation base: `38fa9169fcaf362f6e1899e4c41d88252c292d8d`. The latter has no product-source delta. Read the [implementation plan](../plans/2026-12-11-wf-l10n-01-client-languages.md), [laptop procedure](../../acceptance/WF-L10N-01-LAPTOP.md), [evidence record](../../acceptance/evidence/WF-L10N-01.md), [testing policy](../../engineering/TESTING_CI_POLICY.md) and [recovery contract](../../engineering/RECOVERY_CONTRACT.md).

## 1. Outcome and dependency

An ordinary Windows user can choose **Tiếng Việt** or **English** before signing in. The choice is saved for that Windows account and takes effect when a new application process starts. The current process continues using its original UI language, preserving its open editors and commands.

Implement and qualify [WF-DESIGN-01](2026-12-11-wf-design-01-designer-resources.md) first. Its application-resource separation is the foundation for bilingual startup messages and safe Form resources. Both increments remain PLANNED until their own implementation and verification exist. WF-05 retains its accepted scope and historical Designer failure.

Use `vi-VN` and `en-US` as the only supported preference values. Neutral resources remain Vietnamese; English resources use `.en-US.resx`. This increment covers the currently delivered client UI, including sample/preview surfaces. It preserves `net48`, Windows x64, current dependencies and the Krypton pin.

Instantly translating all open tabs, changing numeric/date conventions, translating business records, changing backend localization, and publishing a new release are outside this increment. No live language-reload framework or new dependency is needed.

The Owner also selected [WF-ICON-01](2026-12-11-wf-icon-01-ribbon-navigation.md) for Ribbon/Navigation pictograms. Its raw embedded PNGs are culture-neutral, outside this translated-string inventory, and use stable identifiers rather than captions. When the two features are integrated, repeat the affected minimum-size/long-English-label layout checks on the actual combined candidate. Icon availability alone does not establish English UI qualification.

## 2. Current capability and resource owners

At the reviewed source baseline there is no client-language selector, saved UI-culture preference, production assignment to `CurrentUICulture`, or English satellite resource set. `ShellText` already performs resource lookup using `CurrentUICulture`, but the available neutral resources supply Vietnamese text.

The seven existing neutral `.resx` files contain 566 data entries at that baseline. This is an inventory observation, not a permanent acceptance count. WF-DESIGN-01 moves ten application messages out of `WorkbenchForm.resx` and may normalize Designer-owned property keys. Rebuild the inventory from the actual implementation candidate after that dependency.

| Resource owner after WF-DESIGN-01 | English counterpart | Coverage |
| --- | --- | --- |
| `Resources/ApplicationStrings.resx` | `Resources/ApplicationStrings.en-US.resx` | Early argument/probe/startup/configuration diagnostics and preview status messages. |
| `Views/ShellStrings.resx` | `Views/ShellStrings.en-US.resx` | Shell, navigation, session, common actions, close/update messages and new language controls. |
| `Views/MasterStrings.resx` | `Views/MasterStrings.en-US.resx` | Client-owned master-data fields, actions, validation and errors. |
| `Views/PurchaseStrings.resx` | `Views/PurchaseStrings.en-US.resx` | Purchasing/sales, inquiries, reporting, administration and support captions/messages currently held here. |
| `Views/WarehouseStrings.resx` | `Views/WarehouseStrings.en-US.resx` | Transfer, count, adjustment, return and related operation UI. |
| `Views/DocumentStrings.resx` | `Views/DocumentStrings.en-US.resx` | Local document catalogue, demo labels, instructions and validation. |
| `Views/BindingStrings.resx` | `Views/BindingStrings.en-US.resx` | Binding trial labels, local fixture text and user instructions. |
| `Views/WorkbenchForm.resx` | `Views/WorkbenchForm.en-US.resx` | Designer-owned preview captions, accessibility text and control/collection property resources. |

Inventory every current consumer, including `ShellText`, `DocumentSample.Text`, `BindingText`, the WF-DESIGN-01 `ApplicationText`, and the representative Form. Add new language-selection messages to an appropriate existing owner; do not create overlapping lookup chains or rely on a key accidentally resolving from another set.

The existing **Quản trị → Ngôn ngữ / Bản dịch máy chủ** screens manage `Services/Administration/Language/*` and `Translation/*` under `Administration:Translation`. Their selected language is the server translation-edit target. They remain separate from the local UI preference and do not grant, hide or populate the client-language selector.

## 3. Selector and process behavior

Expose a clearly named **Ngôn ngữ giao diện / UI language** command in the Shell's appearance/preferences area, available while signed out and without administrator permission. Use Krypton controls. The two choices retain recognizable endonyms, **Tiếng Việt** and **English**.

The preference UI shows the active process language and the saved language for the next start. An explicit Save persists the selected choice; Cancel leaves the saved preference unchanged. Explain that applying the preference requires starting the application again. No restart button, forced exit or automatic relaunch is included in this release.

| Action | Result |
| --- | --- |
| Open preferences | Show the fixed active language and freshly read saved next-start preference. |
| Save another supported language | Persist it and show it as pending; the current Shell, tabs and dialogs retain their active language. |
| Save the active language | Remove the pending difference after a successful write. |
| Cancel | Keep the previous saved preference. |
| Write fails | Keep the previous saved/pending state and display an actionable localized error; do not report success. |
| Another instance saves a choice | Last successful explicit write wins for future starts; existing processes keep their active culture. No file watcher is required. |

Selecting a language must not recreate the Shell or page controls, replace ViewModels, clear pending cell text, change command tuples, refresh permissions or trigger a server request. Normal close continues to use existing Save/Discard/Cancel and in-flight/uncertain-operation guards. Language selection cannot make an unresolved mutation safe to discard.

The preference is per Windows account, independent of the signed-in MyWHMS account. Signing in/out or changing a backend translation-edit target does not change the active client language. A new process reads the latest saved preference even if another process is still running in a different language.

## 4. Preference storage and early startup

Store only the language token in `%LOCALAPPDATA%\MyWHMS.WinForms\ui-language.txt`. This stable per-Windows-user location is shared by that user's installations and is independent of `UpdateInstallation`'s custom application-data root. Keep it outside application binaries and staged packages. Verify that the OS known-folder result is nonempty and rooted before combining paths; an unavailable result selects Vietnamese and makes saving unavailable, without reading a working-directory-relative file.

The reader uses only .NET Framework base class library APIs. Bound the complete file to 64 bytes, decode UTF-8 with an optional BOM, allow at most one final CRLF/LF, and accept only exact `vi-VN` or `en-US`. Reject arbitrary culture names, surrounding whitespace, multiple lines and malformed encoding. Missing file means the default `vi-VN`; invalid, unsupported or unreadable input also selects `vi-VN` and records a nonfatal recovery indication. Do not expose raw invalid file contents in UI/logs or overwrite the file merely because startup could not read it.

Write a canonical token through a same-directory temporary file and atomic replacement of this file only. A failed write preserves the prior preference and honest UI state. Do not rewrite `client.settings.json`, layout, credentials or editor data. Unit tests can inject a temporary preference directory; production gets no new CLI/environment override or test-only startup mode.

Planned implementation seams are `Bootstrap/UiLanguagePreferenceStore.cs`, BCL-only `Bootstrap/UiLanguageStartup.cs`, and `Views/UiLanguageDialog.cs`. `UiLanguageStartup.Initialize` returns a small `UiLanguageContext` containing the active culture, store and recovery indication for runtime composition. Pass that context to the Shell/dialog. Do not add a global language event bus or read the real user profile from Form/Designer constructors; hosted fixtures inject a temporary store/context.

Initialize the preference once **before `StartupOptions.Parse`** and before any application text or caption-bearing UI is materialized. This path cannot require Form types, Krypton, DI, `UpdateInstallation`, general configuration, JSON packages, logging or HTTP. Read failures are contained; they never make startup fail.

Set the current thread's `CurrentUICulture` and `DefaultThreadCurrentUICulture` from the resolved token. Do not set `CurrentCulture` or `DefaultThreadCurrentCulture` as a consequence of language selection. Capture the active language for the process; writing a pending choice does not mutate either UI-culture value in that process.

Invalid arguments still return `64`; probe failures remain nonzero and produce no success report or modal window, including incomplete-package cases. `WriteSafeError` retains its best-effort boundary. The bounded language-token read is now an explicit startup input; it does not authorize reading server settings or starting the backend in diagnostic mode.

## 5. Complete translations and fallback

Provide real English text for every client-owned user-facing string in the delivered scope: Ribbon/menu/tab captions, commands, dialogs, column/field names, statuses, validation/recovery instructions, accessibility names, tooltips and client-generated output headings. Review terminology across modules and preserve format argument meaning and mnemonic usability.

Audit default captions/buttons/menus owned by the used Krypton controls against the exact pinned public localization API. Configure those that the application owns through that API; do not silently classify translatable Krypton text as OS-owned or patch vendor source. Record a concrete unsupported surface as a remaining qualification if the pinned API cannot supply the required text.

Keep proper names, product codes, technical identifiers and conventional symbols unchanged when appropriate; record intentional equal VI/EN strings in a small reviewable exception list. A copied Vietnamese value, key name or neutral fallback is not an English translation. Tests that only call `GetString` and receive nonempty Vietnamese fallback cannot establish coverage.

Verify culture-specific resource membership with fallback disabled, plus actual English values through runtime lookup. Compare required keys and placeholder contracts within each owner. For Designer resources, distinguish translatable string properties from metadata, objects and layout values; use semantic property/collection verification instead of mechanically requiring every serialized field to have translated text.

Create and maintain the Form's culture-specific properties through its qualified Designer workflow. Verify both Designer language modes: perform at least one actual dirty Save/close/reopen in `(Default)` and at least one in `en-US`, with a distinct harmless localizable property edit that persists in the intended language. Confirm the English edit does not overwrite the neutral value and that the neutral edit does not silently erase the English override. Retain the per-language resource/code diffs and restore trial-only changes through the reviewed workflow before final qualification. Verify both resource representations without moving application messages back into Form resources or changing font/DPI/cleanup behavior. Earlier neutral-only Designer evidence does not by itself qualify the new English resource variant.

Use a small set of independent expected English phrases and formatted messages to detect a mislabeled neutral satellite, combined with review of the full translation inventory. Key parity alone cannot judge translation quality. Test missing-key and missing-satellite controls in disposable copies; retain their expected failures without corrupting the accepted stage.

Neutral Vietnamese remains the resource fallback for unsupported cultures and degraded packages. A missing English satellite may still permit neutral diagnostic fallback, but that degraded result fails English/package acceptance. The valid release must contain actual `en-US` resources; do not label fallback as successful bilingual operation.

WF-DESIGN-01's earlier `en-US`-to-neutral expectation is stage-specific because that increment has no English resources. Once this increment adds them, update its affected regression expectation: `en-US` must return English, while a distinct unsupported culture demonstrates neutral fallback. Preserve historical receipts and their original resource inputs.

Server/user data stays unchanged: item/customer/warehouse names, free-text notes, identifiers and server translation records are data, not client UI strings. Server-generated exports retain their existing backend language contract. Native OS-owned dialog text follows the OS; localize the client-owned title/prompt and record that boundary rather than promising to translate Windows itself.

## 6. Business data and visual invariants

Existing decimal/date entry and display contracts remain authoritative. `PurchaseEditor`, `WarehouseEditor` and the sample document currently use explicit `vi-VN` conventions; other formatting uses the existing current-culture policy. UI-language selection must not silently harmonize or replace those choices.

English instructions must describe the real rules, for example **Date (dd/MM/yyyy)** and comma-decimal input where that editor requires it. Test partially typed values such as `1,`, exact high-precision amounts, dates and identifiers with leading zeros/large values. The same valid business input produces identical typed command values and invariant HTTP JSON under either UI language.

Keep control identity, selected row/cell, unsaved values, revision and operation identity stable when saving a pending preference. The language dialog owns focus while open; restore the editor's focus/selection on return without committing, normalizing or discarding its pending cell text. No drafts or mutation tuples are serialized to disk. Restart only after the user completes the normal close path; a new process does not restore RAM-only unsaved data.

Qualify longer English captions at the current minimum window size and recorded DPI/palette. Check Ribbon groups, tabs, labels, grid/list headers, lookup popups, close/recovery dialogs and scrollable forms. Preserve the central 10.5pt body font and DPI policy; do not shrink fonts or hide required actions to fit translated text. Fix only concrete layout defects found in the affected surfaces.

## 7. Acceptance matrix

All new cases start **NOT_VERIFIED**. Their outcomes are independent from design approval, WF-DESIGN-01 results and existing business/platform evidence.

| Case | Label | Observable acceptance |
| --- | --- | --- |
| L10N-01 | Language entry and authorization independence | Signed-out and ordinary-user clients can select exactly Tiếng Việt/English without backend calls, server language records or admin permission. |
| L10N-02 | Preference lifecycle and fixed session culture | Successful Save persists `vi-VN`/`en-US`, active and pending are accurate, Cancel/write failure preserve prior preference, and the current process remains in its original language. |
| L10N-03 | Complete translated resource contract | Every applicable client-owned string has real English content, correct keys/placeholders/mnemonics/accessibility semantics and reviewed exceptions; fallback cannot satisfy translation coverage. |
| L10N-04 | Packaged resources and startup diagnostics | The real staged `en-US` satellite supplies English UI/early diagnostics; invalid arguments, probe failure and missing dependencies preserve exit/no-window contracts in observed languages. |
| L10N-05 | Restart round trip and recovery defaults | VI→EN→VI through actual UI and normal restarts persists per Windows user; missing/invalid/unreadable preferences safely select `vi-VN`; separate users remain isolated. |
| L10N-06 | Editor and operation safety | Saving a preference preserves open controls, pending input and command identity; dirty Cancel/Save/Discard and in-flight/uncertain close guards retain their normal behavior. |
| L10N-07 | Business format and wire invariance | UI language leaves existing number/date/ID interpretation and typed/invariant request bodies unchanged, including boundary and partially entered values. |
| L10N-08 | Visual/accessibility qualification and evidence | Representative delivered surfaces are usable in both languages with recorded theme/DPI, meaningful accessibility text and exact build/package/GUI/CI provenance; unobserved conditions remain explicit. |

This qualifies the declared language scope on recorded environments. It does not close whole-product gates, certify all OS/DPI combinations or requalify backend behavior merely because a caption is translated.

## 8. Test, package and evidence boundaries

Use focused `UiLanguagePreferenceTests` and `ClientLocalizationResourceTests` in `MyWHMS.Client.Tests.Bootstrap`, hosted `UiLanguageSelectionTests` in `Binding`, and `UiLanguageContractTests` in `Integration`. The contract tests use existing HTTP fixtures to compare actual typed payloads; they need no live backend. Isolate culture-changing tests and restore their thread/default culture state.

Extend existing PackageProbe assertions and its trusted diagnostic allowlist with the exact three English counterparts of its existing Vietnamese messages. Retain bounded capture and redaction. It reads the existing user token only, never changes it, and records the effective language of the invocation. A Vietnamese-only CI environment cannot claim English subprocess qualification.

The harness detects preference drift during an invocation instead of attributing mixed language inputs to one stable result. Expected diagnostics use independent trusted literals. Existing `ShellTests` construction must receive temporary stores/contexts so hosted tests do not depend on the operator's real language preference.

The [laptop procedure](../../acceptance/WF-L10N-01-LAPTOP.md) selects English through actual UI, starts the same candidate normally and repeats PackageProbe against the same stage; it then reverses the sequence. Do not rely on a child `LOCALAPPDATA` environment override to redirect .NET Framework special-folder resolution. Preference unit tests use injected temporary directories instead.

Verify the actual stage and package manifest contain `en-US/MyWHMS.WinForms.resources.dll` with the expected assembly/resource identity, and that nested culture files survive the existing packaging path. Inspect the hash-verified staged satellite bytes directly (isolated byte-load or an equivalent manifest/resource reader), not an assembly resolved from the test-output directory or a cached parent ResourceManager set. Independently verify required English resource names, values and placeholders in those bytes, then exercise normal resource lookup in the actual staged process. The disposable missing-satellite control must reach the specific deployment/content assertion and fail even when the test runner has a valid English satellite; a generic inventory/hash preflight rejection alone is not proof that the assertion detects the omission. This is bounded package-content qualification, not a new Onova release/update trial. Never mutate the accepted package for a negative control; clone it.

One locked build/stage supplies compatible focused checks and both language process runs. Keep language preferences stable within each invocation, and record culture separately from source/build identity. Interactive layout, actual restart, CI and Owner acceptance remain distinct. Reused evidence retains original tested SHA, full-delta analysis and language/environment limits.

## 9. References

- [Owner decisions](../../decisions/OWNER_DECISIONS.md): initial Vietnamese default, later English intent and RAM-only work boundaries.
- [WF-09 evidence](../../acceptance/evidence/WF-09.md): existing backend Language/Translation administration scope.
- [UI design system](../../ui/UI_DESIGN_SYSTEM.md): localization, fonts, layout and accessibility rules.
- [ResourceManager.GetString](https://learn.microsoft.com/en-us/dotnet/fundamentals/runtime-libraries/system-resources-resourcemanager-getstring): lookup by UI culture and resource fallback.
- [Resource manifest naming](https://learn.microsoft.com/en-us/dotnet/core/resources/manifest-file-names): naming/metadata context; inspect actual SDK-style net48 output for this project.

The references describe mechanisms and earlier scope. They are not evidence that bilingual client behavior has already run.
