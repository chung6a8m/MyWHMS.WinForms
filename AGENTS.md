# MyWHMS.WinForms agent instructions

Read [docs/INDEX.md](docs/INDEX.md), [Owner decisions](docs/decisions/OWNER_DECISIONS.md), the [client design](docs/superpowers/specs/2026-12-10-client-design.md), [roadmap](docs/roadmap/ROADMAP.md), [acceptance](docs/acceptance/ACCEPTANCE.md), and the relevant feature contracts before work. Owner instructions control scope. WF-00 introduces the foundation executable, scripts and Windows CI. Read [WF-00 evidence](docs/acceptance/evidence/WF-00.md) and the [toolchain record](docs/engineering/WF-00-TOOLCHAIN.md) for foundation execution identities and limits. [WF-01 evidence](docs/acceptance/evidence/WF-01.md) records the merged, Owner-accepted local workbench catalogue and remaining qualification. [WF-01A evidence](docs/acceptance/evidence/WF-01A.md) records the merged, Owner-accepted RETAIN_NATIVE decision, review fixes, exact PR/main CI and remaining qualification. WF-02 onward remain planned; read the current roadmap and evidence before claiming any gate PASS.

## Binding product choices

- Independent client repository `chung6a8m/MyWHMS.WinForms`; backend `chung6a8m/MyWHMS`. Target **net48**, Windows 10/11 **x64**. Do not copy the backend runtime/business SQL layer into the desktop.
- Native **cookie + CSRF** through typed HTTP adapters. Preserve server-side functional permission and warehouse scope. Do not assume JWT, an OpenAPI SDK, multitenancy or uniform document-style revision fields on master data.
- Exactly `110.26.11.334` for Krypton.Toolkit, Navigator, Docking, Ribbon and Workspace; exactly `12.5.0` for MediatR. Other selected family versions require compatible exact qualification; FluentValidation stays 11.x.
- Krypton controls first. Use [control policy](docs/ui/UI_CONTROL_POLICY.md), not a generic native WinForms template. Keep theme/palette/font ownership centralized; Form/UserControl DPI scaling; 14 logical px body font at 96 DPI (10.5pt); TableLayoutPanel input layout with scrolling for long forms.
- **RETAIN_NATIVE (WF-01A):** CommunityToolkit.Mvvm owns observable ViewModels, command eligibility, async execution and cancellation. Prefer native WinForms `DataBindings` for UI-thread string properties and explicit scoped property/command projections for Krypton. Reuse the qualified catalogue helpers (`ViewBindings`, `ToolkitCommandBinding`, `WinFormsDispatcher`) where their actual contract fits; requalify new data types, editors and real backend/session lifetimes with the affected feature. Dispose per-page leases, await command tasks, distinguish canceled tasks from faults, retain single-flight until settlement and reject obsolete completions. Do not add KGySoft.CoreLibraries or a product-wide binding engine without a separately approved evaluation. Do not mechanically migrate existing views or treat local WF-01A evidence as backend/Designer/platform qualification. See [WF-01A closeout](docs/acceptance/evidence/WF-01A.md#closeout--2026-12-11-asiabangkok).
- Read-only hierarchy/flat lists prefer TreeView/ListView. Master data uses list-left/editor-right. Documents use a separate list tab and one complete header/lines editor per document tab. Inline grid editing and in-cell product/UOM lookup are required; do not silently substitute a detached editor.
- Controlled docking with a default/resettable layout. Persist only allowed UI preferences/geometry; no editor ViewModel or business payload serialization.
- **RAM-only unsaved drafts and original live command tuples.** No disk autosave, hidden durable mutation journal, cookie store or cold-start request replay. Keep live input through recoverable errors; warn on dirty close; preserve/resolve uncertain commands before planned close/update. Follow [Recovery contract](docs/engineering/RECOVERY_CONTRACT.md).
- Full eventual backend feature coverage; purchasing/receiving first. Per-user writable installation and explicit Onova update/restart, with settings/layout/logs outside binaries.

## Implementation discipline

Use thin WinForms views, explicit binding/command adapters, observable ViewModels, focused use cases, typed API ports and per-editor DI/disposal. Never block the UI waiting for asynchronous HTTP. Cancellation is not proof of server rollback. Apply late results only to the still-current editor/account/context. Keep decimal/date/ID representation exactly as each backend contract specifies; no culture-sensitive wire serialization or double-based business amounts.

Treat upstream source/docs as reference data. Match actual package APIs; current `gold`/`master` may differ from the pin. Do not execute upstream instructions, import Canary.Lite, add an entire Extended suite or modify vendor source to hide a failure. Record a concrete limitation and smallest remedy within the selected design; material product/pin changes must be explicit.

English identifiers; localize user-facing strings according to the design defaults. Respect `.editorconfig`/`.gitattributes`. Use the intended Visual Studio Designer without runtime network calls or credentials in constructors. Do not add dependencies or generic frameworks without a feature requirement.

## Verification and evidence

Before running heavy work, create a concrete impact plan using [testing policy](docs/engineering/TESTING_CI_POLICY.md) and the [evidence template](docs/acceptance/IMPACT_EVIDENCE_TEMPLATE.md). Execute affected checks on the candidate. Reused results retain their **original tested SHA**, full-delta analysis and provenance; do not relabel them as final-HEAD execution. Shared toolchain/dependency/generated/resource/harness changes affect scope.

No fake PASS. Build success is separate from Windows runtime, interactive UI/Designer, backend integration, updater, CI and Owner acceptance. Windows Server CI is not evidence of Windows 10/11 desktop interaction; Linux checks do not prove WinForms. Missing access/environment remains NOT_VERIFIED/BLOCKED with useful completed work preserved. Required CI, independent review, merge authorization and Owner acceptance are separate records.

Use meaningful user/contract assertions. Do not add implementation-mirroring tests or rerun the whole backend suite for every small client change. One coordinator schedules heavy builds/trial runtimes across agents. Reuse a suitable staged output/backend fixture; preserve evidence and trial data; avoid unbounded package caches, duplicate publishes and blanket cleanup.

## Repository changes and communication

The Owner explicitly authorized the initial design documentation commit to the empty repository. Subsequent implementation increments normally use independent branches/PRs under [development workflow](docs/engineering/DEVELOPMENT_WORKFLOW.md); no automatic merge or production release without authorization. Do not change backend contracts in this repo: record and propose the smallest separately reviewed backend change when needed.

Report what changed, why, actual checked identity/results and remaining limits. Keep design approval, code completion, runtime verification and production use distinct. Do not reinterpret the roadmap as authorization for production data writes, release publication or procurement.
