# Owner decisions

Recorded: 2026-12-10. Product: MyWHMS.WinForms. Source: the Owner's initial requirements, eight interview selections and subsequent instruction to prepare and commit the design dossier. These decisions authorize this design baseline; they are not runtime acceptance, permission to deploy, or a claim that a client already exists.

## Initial requirements

| ID | Owner requirement | Binding interpretation |
| --- | --- | --- |
| BASE-01 | Independent client in `chung6a8m/MyWHMS.WinForms`, connecting to `chung6a8m/MyWHMS` | Separate UI/release repository; backend owns business persistence, authorization and authoritative transitions. |
| BASE-02 | Target `net48` | Application executable targets .NET Framework 4.8. Do not silently retarget to modern .NET. |
| BASE-03 | Krypton Suite V110 with exact temporary pins; Krypton controls before native WinForms | All five named packages use `110.26.11.334`. No floating versions, Canary/Lite substitution or unapproved vendor fork. |
| BASE-04 | Default font equivalent to 14px | Use a 96-DPI logical baseline; 14px equals 10.5pt. Font family and named styles below are engineering choices, not an additional Owner selection. |
| BASE-05 | Form/UserControl use DPI scaling; TableLayoutPanel for input layout; long input surfaces scroll | Apply one consistent DPI convention and a scrollable input-container pattern. Grid rows use their grid editor; document header fields use the input-layout pattern. |
| BASE-06 | Prefer TreeView/ListView for read-only lists | Use hierarchy for trees and Details-style lists for flat records; assess server-side search/paging separately. |
| BASE-07 | Master Data: list left, edit right. Documents: separate master/list and detail/editor tabs | A document editor contains its own header and lines; multiple documents can be open. |
| BASE-08 | CommunityToolkit.Mvvm, FluentValidation, Microsoft.Extensions.DependencyInjection, Microsoft.Extensions.Configuration, Serilog, MediatR 12.5, MiniExcel, Onova, xunit.v3 | Preserve the selected library families. MediatR is pinned to `12.5.0`. Qualify and record exact compatible versions for other packages during WF-00. |

## Interview decisions

| ID | Selection | Accepted behavior | Consequences for implementation |
| --- | --- | --- | --- |
| OWN-WF-01 | A | Reuse MyWHMS cookie authentication and CSRF through a dedicated API-client layer. | Share session coordination across tabs. Preserve native server authentication, account binding, permission and warehouse checks. JWT/native refresh-token infrastructure is not a prerequisite for this baseline. |
| OWN-WF-02 | A | Edit document lines directly in a grid; prioritize KryptonDataGridView with product/UOM lookup inside the editing cell. | Qualify keyboard navigation, commit/cancel, validation, focus and stable line identity before expanding document screens. |
| OWN-WF-03 | B | Keep unsaved document/editor data only in memory for the currently running application. | Preserve editors through transient network/session failures. Warn on close. A process crash can lose unsaved data. No automatic disk draft store or restart restoration of unsaved edits. |
| OWN-WF-04 | A | Tabbed Workbench with controlled docking. | A usable default layout, central document tabs, dock/pin/auto-hide/float support for auxiliary panels, user layout preferences and reset-to-default. |
| OWN-WF-05 | A | Long-term coverage of all MyWHMS functionality. | Cover master data, purchasing, sales, inventory, reporting, settings and administration incrementally; coverage is measured by backend behavior and permission, not identical web widgets. |
| OWN-WF-06 | A | Purchasing and receiving are the first complete business flow. | Required master data -> purchase order -> receipt -> inventory inquiry/reconciliation. Split into reviewable increments. |
| OWN-WF-07 | A | Windows 10/11 on 64-bit machines. | Target `net48`, release/test Windows x64; record the exact qualified OS builds. No implied qualification for every Windows release, Windows x86, Linux UI or macOS. |
| OWN-WF-08 | A | Per-Windows-account distribution, with Onova updates from a user-writable installation directory. | User starts update/restart. Resolve unsaved-editor prompts and uncertain/in-flight actions first. Keep settings, layout and logs outside binary files. |

## Exact Owner pins

| Package | Version |
| --- | --- |
| Krypton.Toolkit | 110.26.11.334 |
| Krypton.Navigator | 110.26.11.334 |
| Krypton.Docking | 110.26.11.334 |
| Krypton.Ribbon | 110.26.11.334 |
| Krypton.Workspace | 110.26.11.334 |
| MediatR | 12.5.0 |

## Storage boundary for OWN-WF-03

Persisted user settings, log files and layout geometry are allowed. They are not permission to persist unsaved business payloads, passwords, authentication cookies or a hidden mutation queue. Do not serialize editor ViewModels as workspace state. Do not write complete request/response bodies to logs as a recovery mechanism.

Uncertain submitted commands are distinct from unsent edits. This baseline keeps their actionable original tuple in the live session only; do not infer an authorization to add a durable operation journal. A deliberate close/update waits for reconciliation or is cancelled. After an unexpected process loss, re-read authoritative server state and never automatically replay the lost request. Extending recovery across process restarts needs an explicit scoped design change. See [Recovery contract](../engineering/RECOVERY_CONTRACT.md).

## Engineering defaults, not extra Owner decisions

- Segoe UI 10.5pt for body text at a 96-DPI design baseline; centralized semantic styles and theme service.
- Thin WinForms views with observable ViewModels, explicit binding/command adapters and scoped editor lifetimes.
- Client business services consume typed HTTP adapters; no reference to the backend's `net10.0` web assembly and no direct SQL business connection from the client.
- SDK-style/PackageReference and central exact dependency management, subject to Windows/Visual Studio qualification in WF-00.
- FluentValidation must use a compatible 11.x version; exact remaining patch pins, compiler and test runner are engineering qualification outcomes.
- First-party code identifiers are English; initial user-facing business UI is Vietnamese, with localization resources allowing English later. Do not turn this default into an unapproved full localization expansion of WF-00.
- Windows worktree text convention: UTF-8 with BOM and CRLF for project text; tooling-sensitive configuration and future web/JSON/YAML files use the exceptions in `.editorconfig`/`.gitattributes`.
- Public source/docs references are read-only provenance. Do not copy an entire vendor repository or upstream instruction set into runtime code.

## Approved follow-up — WF-L10N-01

Recorded: 2026-12-11 (Asia/Bangkok). The Owner accepted the WF-L10N-01 proposal and explicitly requested the necessary documents be committed on [PR #13](https://github.com/chung6a8m/MyWHMS.WinForms/pull/13). This records the follow-up design approval; code delivery, runtime acceptance and merge retain separate evidence/authorization.

| ID | Approved behavior | Implementation boundary |
| --- | --- | --- |
| OWN-WF-L10N-01 | A local English/Vietnamese UI-language choice available before login, persisted per Windows user and effective at the next application start. | Cover current delivered client-owned UI and startup/errors with genuine translations; keep numeric/date/wire contracts and live unsaved data intact. Backend Language/Translation management is independent. |

The [WF-L10N-01 specification](../superpowers/specs/2026-12-11-wf-l10n-01-client-languages.md) and [plan](../superpowers/plans/2026-12-11-wf-l10n-01-client-languages.md) make this approval concrete. Supported identifiers `vi-VN` / `en-US`, neutral Vietnamese resources plus `.en-US.resx`, a bounded BCL-only preference file and no restart button in the first version are engineering choices within the approved behavior. They do not add a regional-format selector, live retranslation or backend translation synchronization. WF-DESIGN-01 resource preservation precedes implementation qualification. Both increments remain PLANNED / NOT_VERIFIED as recorded in their evidence.

## Approved follow-up — WF-ICON-01

Recorded: 2026-12-11 (Asia/Bangkok). The Owner explicitly chose **option A**, accepted the WF-ICON-01 proposal and requested its necessary documents on [PR #13](https://github.com/chung6a8m/MyWHMS.WinForms/pull/13). This records design selection and documentation authorization, separate from implementation/runtime acceptance and merge.

| ID | Approved choice | Binding behavior |
| --- | --- | --- |
| OWN-WF-ICON-01 | Microsoft Fluent UI System Icons, Regular baseline; small icons alongside text; theme-aware transparent PNGs embedded in the client. | Cover existing Ribbon commands and Navigation groups/items, preserve compact layout and interactions, source/license provenance and stable identifiers, and qualify a representative Windows trial before full coverage. |

The [specification](../superpowers/specs/2026-12-11-wf-icon-01-ribbon-navigation.md), [plan](../superpowers/plans/2026-12-11-wf-icon-01-ribbon-navigation.md) and [icon map](../ui/WF-ICON-01-ICON-MAP.md) define the handoff. Keep the current Medium Ribbon, language-neutral pictograms and existing captions. Raw PNG embedding, a finite palette/DPI asset set, a small shared catalogue and the exporter pin are engineering choices within the approved direction. This does not adopt a Fluent UI framework, runtime SVG/font rendering, a large-button Ribbon redesign or icon expansion into every grid/tab/status surface. The three PR #13 dossiers remain separately traceable and PLANNED / NOT_VERIFIED.

## Change control and current status

Owner decisions outrank engineering defaults and copied examples. A contradiction must be stated with its concrete effect; do not silently substitute native controls, another framework, persistent drafts or a different authentication system. Routine implementation choices within this baseline do not require another Owner interview.

All application increments and runtime acceptance gates start as **PLANNED / NOT_VERIFIED**. The documentation commit is evidence of recorded design only. [Roadmap](../roadmap/ROADMAP.md) and [acceptance](../acceptance/ACCEPTANCE.md) define the implementation boundary.
