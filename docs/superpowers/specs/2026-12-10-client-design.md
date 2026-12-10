# MyWHMS.WinForms client design

Date: 2026-12-10. Status: design prepared and committed at the Owner's request after the eight interview decisions. Runtime status: **NOT_VERIFIED**. Binding inputs: [Owner decisions](../../decisions/OWNER_DECISIONS.md).

## Intent and first outcome

Build an independent native Windows workbench for the existing MyWHMS backend. Users work with multiple documents, keyboard-driven line entry, inline product/UOM lookup and consistent Krypton theme/DPI behavior. Business transitions and warehouse authorization continue to execute in MyWHMS.

The first complete outcome is a Windows x64 user signing in, maintaining required purchasing master data, opening multiple purchase orders, creating/posting a receipt and reconciling inventory through authorized server queries. Implementation is incremental; a first-flow release does not imply full business parity.

## Goals and boundaries

- Application target `net48`; initial qualified platform Windows 10/11 x64.
- Five Krypton packages at exactly `110.26.11.334`; MediatR at `12.5.0`; other selected library families qualified and pinned in WF-00.
- Workbench uses a useful default layout, independent document tabs and controlled auxiliary-panel docking.
- Forms/UserControls use DPI scaling; body text is 14 logical pixels at 96 DPI (10.5pt); form inputs use TableLayoutPanel-based patterns and scroll when long.
- TreeView/ListView are preferred for read-only hierarchy/flat lists. Master-data editors are list-left/detail-right. Document lines use inline grid editing and in-cell lookup.
- Long-term coverage follows backend business, reporting, configuration and administration capabilities.
- Native cookie/CSRF authentication is reused through HTTP. Do not copy server business state/SQL services into the client or couple the client to the `net10.0` web assembly.
- **No disk autosave of unsaved drafts, offline posting, automatic mutation queue or process-restart restoration of unsaved editor state.** Loss after an unexpected process termination is an accepted consequence of OWN-WF-03 B.
- Per-user settings/layout/logs persist separately from binaries. They cannot become a disguised draft or token store.
- Onova applies an update when the user requests it and the live workbench can close safely.

## Approaches considered and Owner choices

| Decision | Alternatives considered | Chosen and reason for the proposed design |
| --- | --- | --- |
| Authentication | Reuse native cookies/CSRF; add desktop JWT/refresh-token backend increment | Owner chose native cookies/CSRF. Existing backend HTTP consumers provide a concrete integration reference and reduce initial backend scope. |
| Document-line UX | In-cell grid editing; read-only list plus separate line panel | Owner chose inline grid/lookup for direct document entry. Qualification must prove editing/focus behavior before scaling to many modules. |
| Draft preservation | Disk-backed restore; live-process RAM only | Owner chose RAM only. Live-session error recovery is required; cross-process draft recovery is deliberately excluded. |
| Shell | Controlled docking; fixed auxiliary-panel layout | Owner chose controlled docking with a default and reset. Keep document lifecycle independent of layout geometry. |
| Product scope | Full backend feature coverage; daily operations with web-only administration | Owner chose full eventual coverage, delivered as independently reviewable increments. |
| First flow | Purchasing/receipts; sales/delivery; stock counts | Owner chose purchasing/receipts, providing reusable master-data and document-editor patterns. |
| Platform | Windows 10/11 x64; additional legacy/x86 targets | Owner chose Windows 10/11 x64; exact build qualification is recorded later. |
| Distribution | Per-user writable location; machine-wide administration | Owner chose per-user delivery and Onova updates, reducing installation privilege needs. |

These are the final interview choices. The rejected RAM/disk alternative must not be accidentally reintroduced by a generic recovery framework.

## Architecture

Use four cohesive production components: WinForms composition/UI, application/ViewModels, typed API integration, and Windows infrastructure. Application ports isolate views/use cases from transport and storage implementations. Each editor has its own lifetime, cancellation, transient validation state and source revision. Shared session coordination is account/server bound; background responses cannot update a replaced account or closed editor.

[Client architecture](../../architecture/CLIENT_ARCHITECTURE.md) defines the dependency and state boundaries. [Backend integration](../../architecture/BACKEND_INTEGRATION.md) defines current native HTTP contracts and qualification gaps. [Business scope](../../domain/BUSINESS_SCOPE.md) maps backend capabilities to client increments.

## UI design and interaction contract

The workbench owns command routing to the active page. Ribbon, shortcuts and page actions invoke the same commands and permission/busy-state policy. Every close path reaches the same dirty/in-flight/uncertain-action guard. Reopening a saved document focuses its existing tab; new documents have a temporary unique in-memory key until save assigns an ID.

Master-data forms edit a working copy, preserve selection on cancelled navigation and reject stale asynchronous load results. A document tab contains both header and lines; lookup commit preserves stable line identity after sorting and insertion. Authoritative validation and revisions come from the server.

The reusable catalogue is a **future executable deliverable** of WF-00/WF-01, not a screenshot or a guessed type library. Use [Design System](../../ui/UI_DESIGN_SYSTEM.md), [control policy](../../ui/UI_CONTROL_POLICY.md) and [Workbench patterns](../../ui/WORKBENCH_PATTERNS.md) together. Match examples to the pinned assembly; current online documentation is not automatically version-matched.

## Session and uncertain outcomes

The client distinguishes expired authentication, CSRF rejection, account replacement, functional/warehouse denial, validation/revision conflict and an uncertain mutation outcome. It keeps unsaved input in the existing live editor during session recovery. A changed account or revoked scope cannot dispatch the old editor's data under new authority.

Transport cancellation is not proof of server rollback. Exact command replay is available only where the backend implements it and the original tuple remains available in RAM. Ordinary saves need reconciliation with authoritative persisted state. After process loss the application re-reads server state and does not synthesize/replay the lost request. [Recovery contract](../../engineering/RECOVERY_CONTRACT.md).

## Deployment and evidence

Initial delivery is per Windows account, x64, with user-controlled Onova update/restart. Resolve dirty and uncertain/in-flight work before planned shutdown. Qualify package trust, extraction/replacement, startup, resource/dependency loading and safe recovery separately; do not assume Onova supplies every installer, authenticity or rollback guarantee. [Distribution contract](../../engineering/DISTRIBUTION_UPDATE.md).

Evidence distinguishes documentation inspection, package metadata, actual Windows execution, UI observation, CI and Owner acceptance. Backend tests may inform new cases; they do not prove this client ran. Later changes use an impact plan and preserve the original SHA of reused receipts. [Acceptance](../../acceptance/ACCEPTANCE.md) and [testing policy](../../engineering/TESTING_CI_POLICY.md).

## What remains for the implementer

Within these approved product decisions, WF-00 chooses and records compatible exact compiler/MSBuild/SDK, test-runner mode and non-Owner package patches; proves VS Designer/runtime startup with pinned Krypton; and records dependencies/licenses. UI builders choose concrete shared control composition and matching palette names after checking the actual assembly. They may not change the owner pin, target, storage, authentication or interaction model to make a test pass.

If a backend lookup/report capability cannot be consumed safely as JSON/file HTTP with existing authorization, record the concrete contract gap. Propose the smallest separately reviewed backend change; do not disable authorization, execute downloaded scripts or connect desktop clients directly to business SQL.

Detailed future implementation plans are created per increment after the preceding evidence exists. [Roadmap](../../roadmap/ROADMAP.md) orders the work; [WF-00 plan](../plans/2026-12-10-wf-00-foundation.md) makes the first increment concrete. This dossier does not implement or qualify any application increment.
