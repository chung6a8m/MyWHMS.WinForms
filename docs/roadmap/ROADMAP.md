# MyWHMS.WinForms roadmap

Updated: 2026-12-11. WF-00 is merged and **OWNER_ACCEPTED / CLOSED (delivered scope)**; target Windows 10/11 interactive, Designer and DPI qualification remain NOT_VERIFIED. G-FOUNDATION remains OPEN. [main push run 48573216167](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48573216167): MAIN_CI_VERIFIED / PASS 2/2 at `333732e5116f5b8094c4149298aa79680ffbcba7`. The remaining foundation desktop/Designer/configuration observations are tracked in [WF-00 evidence](../acceptance/evidence/WF-00.md); carry them forward to WF-01 qualification before claiming G-FOUNDATION PASS. WF-01 is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)** with [PR #2](https://github.com/chung6a8m/MyWHMS.WinForms/pull/2) merged at `e316f552b3f177e790ff1ef076791e3045c08c14` and [main push run 48588751849](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48588751849) MAIN_CI_VERIFIED / PASS 2/2. See [WF-01 evidence](../acceptance/evidence/WF-01.md) for the bounded catalogue and outstanding qualification. G-WORKBENCH, G-EDITOR and G-RECOVERY remain OPEN along with G-FOUNDATION. WF-01A is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)** with **RETAIN_NATIVE**; [PR #4](https://github.com/chung6a8m/MyWHMS.WinForms/pull/4) merged at `ee6225b5c6dbfce5034c7873882fb0752968bf3c` and [main push run 48610138439](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48610138439) MAIN_CI_VERIFIED / PASS 2/2. See [WF-01A closeout](../acceptance/evidence/WF-01A.md#closeout--2026-12-11-asiabangkok) for exact evidence identities and open qualifications. WF-02 is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**; [PR #5](https://github.com/chung6a8m/MyWHMS.WinForms/pull/5) merged at `673e4317cd1a1e1dfa11590c87607c7ba1e056b6`. See [WF-02 closeout](../acceptance/evidence/WF-02.md#closeout--2026-12-11-asiabangkok) for PR/main CI, exact local/backend identities, F5-01 closure and remaining qualification. G-API and G-RECOVERY remain OPEN. WF-03 is **IMPLEMENTED / QUALIFICATION IN PROGRESS**. WF-04A onward remain **PLANNED / NOT_VERIFIED**. [Owner decisions](../decisions/OWNER_DECISIONS.md) control scope.

## Delivery strategy

Deliver a runnable Windows client early, then complete one purchasing/receiving flow before expanding module coverage. Each independent PR has a bounded output and an impact-based acceptance record. A large increment may be split into subincrements with explicit ownership; do not turn the table into a single all-features PR.

Session recovery, dirty guards, account binding and uncertain-command handling are implemented with the features that need them. WF-05 proves the assembled first flow; it is not permission to postpone those behaviors.

The Owner approved a bounded KGySoft evaluation after WF-01 and subsequently accepted the **RETAIN_NATIVE** outcome and delivered WF-01A. The local WinForms trial, scoped command and dispatcher helpers, and STA tests are retained; no KGySoft runtime dependency or automatic migration of existing views is authorized. See [WF-01A evidence](../acceptance/evidence/WF-01A.md) for evaluated and retained identities, local checks and open qualifications.

## Increment map

| Increment | Dependencies | Concrete output | Acceptance focus | Status |
| --- | --- | --- | --- | --- |
| WF-00 — Foundation | Design baseline | SDK-style solution, exact compatible dependency/toolchain lock, Windows net48 x64 build/test path, deterministic configuration/bounded logging, packaged startup and Designer/Krypton/MVVM probes | WF-BASE; actual package graph, source-generator/runner and Windows proof | MERGED / OWNER_ACCEPTED / CLOSED (delivered scope); PR CI PASS; desktop-Designer NOT_VERIFIED; G-FOUNDATION OPEN; [WF-00 evidence](../acceptance/evidence/WF-00.md) |
| WF-01 — Workbench and Design System | WF-00 | Default themed shell, Ribbon/shared commands, document tabs, controlled panel docking, DPI/font/layout catalogue and resettable user preferences | WF-UI and foundational WF-EDIT; RAM-only workspace state | MERGED / OWNER_ACCEPTED / CLOSED (delivered scope); PR and main CI PASS; desktop qualification NOT_VERIFIED where outstanding; G-WORKBENCH, G-EDITOR and G-RECOVERY OPEN · [WF-01 evidence](../acceptance/evidence/WF-01.md) |
| WF-01A — View binding qualification | WF-01 delivered catalogue | Same local Krypton/Toolkit fixture using native bindings and KGySoft.CoreLibraries 10.5.1; scoped async/lifetime checks and bounded/partial/native decision | WF-BIND-01..10; affected WF-BASE, WF-UI-10 and WF-EDIT; existing grid regressions | MERGED / OWNER_ACCEPTED / CLOSED (delivered scope) · RETAIN_NATIVE · PR and main CI PASS 2/2 · platform qualification remains open · [evidence](../acceptance/evidence/WF-01A.md) · [spec](../superpowers/specs/2026-12-10-wf-01a-kgysoft-binding.md) · [plan](../superpowers/plans/2026-12-10-wf-01a-kgysoft-binding.md) |
| WF-02 — Native backend integration | WF-00; uses WF-01 for UI session surface | Typed cookie/CSRF transport, account-bound session/context, permissions/warehouse refresh, structured errors, scoped lookups, download/export adapters and exact transport fixtures | WF-API and applicable WF-REC; see executed checks and open gates in the evidence | MERGED / OWNER_ACCEPTED / CLOSED (delivered scope) · PR and main CI PASS 2/2 · G-API/G-RECOVERY OPEN · [plan](../superpowers/plans/2026-12-11-wf-02-native-integration.md) · [evidence](../acceptance/evidence/WF-02.md) |
| WF-03 — Purchasing master data | WF-01, WF-02 | Required product/UOM/supplier/warehouse/tax/settings views according to backend permissions, list-left/detail-right editors and authorized lookups | Applicable WF-UI/WF-EDIT/WF-API/WF-BIZ; inventory scope for shared vs warehouse-specific data | IMPLEMENTED / QUALIFICATION IN PROGRESS · [scope and evidence](../acceptance/evidence/WF-03.md) |
| WF-04A — Purchase orders | WF-03 | PO list; concurrent independent editor tabs; header plus inline line/lookup grid; save, confirm, cancel and close as permitted by backend lifecycle | WF-EDIT and PO WF-BIZ; precision, source revisions and dirty/close guards | PLANNED / NOT_VERIFIED |
| WF-04B — Receipts and inventory inquiry | WF-04A | Receipt from eligible PO lines, server-driven quantities/value, confirmed/post/reverse/inspect flows and authorized inventory inquiry/reconciliation | Receipt WF-BIZ, WF-API/WF-REC; stable operation tuple and authoritative results | PLANNED / NOT_VERIFIED |
| WF-05 — First-flow qualification | WF-04B | One documented purchase-to-stock walkthrough plus focused failure/recovery qualification on the deliverable | Applicable first-flow gates; distinct local/CI/UI/Owner evidence and limits | PLANNED / NOT_VERIFIED |
| WF-06 — Distribution and Onova | Packaged output from WF-00; safe shell/session guards; first-flow trial after WF-05 | Per-user release layout, trusted-feed/update wrapper, controlled exit/restart, package/runtime validation and operator guide | WF-UPD plus impacted shared cases; local update fixture is distinct from release qualification | PLANNED / NOT_VERIFIED |
| WF-07 — Sales and delivery | Qualified first-flow components | Customer/sales masters, sales order/reservation/fulfillment, delivery and applicable command recovery | New business contract cases plus impacted shared gates | PLANNED / NOT_VERIFIED |
| WF-08 — Remaining warehouse workflows | Applicable existing flows | Transfers, counts, adjustments, returns and their source/dependency/scope rules | Per-workflow state, exact value, permission/scope and recovery evidence | PLANNED / NOT_VERIFIED |
| WF-09 — Reporting, settings, administration and support | Feature dependencies recorded per subincrement | Remaining reports/export/print, company settings, accounts/roles/permissions/warehouse grants, attachments/profile/Todo and other first-party functions in the scope ledger | Completes feature/permission coverage ledger; output and session contracts proven per surface | PLANNED / NOT_VERIFIED |

WF-09 is a coverage group, not a requirement to defer essential settings/administration prerequisites until the end. Any prerequisite needed for the first flow is delivered earlier and its single owning increment is recorded in [Business scope](../domain/BUSINESS_SCOPE.md). Export/print/file preview are explicit workflows; do not claim an unimplemented preview is covered by MiniExcel.

## First usable milestone

On a qualified Windows x64 installation:

1. Start the app and sign in through MyWHMS native cookie/CSRF.
2. See only permitted features and warehouse choices; use purchasing master data.
3. Open two purchase orders independently, use in-cell product/UOM lookup and correct numeric entry.
4. Save/reopen, confirm and create an eligible receipt using authoritative source lines.
5. Post the receipt, observe authoritative status and reconcile stock/value through allowed inquiries.
6. Recover a live editor after a session/network interruption; preserve its unsaved text in RAM and never replay an uncertain mutation blindly.
7. Close normally with the specified prompts. Reopen to retrieve saved server documents, not to restore unsaved local drafts.

Evidence must identify what was actually run, with client/backend SHA, resolved dependency/toolchain identity and exact OS build. The first-flow milestone is not full MyWHMS feature parity or production deployment acceptance.

## Workbench/editor qualification before reuse

WF-01 introduces representative catalogue views; WF-04A qualifies the real document editor against actual HTTP contracts. If an in-cell lookup or pinned vendor behavior fails, first evaluate composition/workarounds within the selected stack. A change in grid library, pin, editing pattern or a vendor patch is a documented scope/impact decision; do not silently move to a detached line editor or native grid to report PASS.

## Integration and test cost

Keep one coordinated backend trial runtime and a bounded selected dataset for a task where practical. Do not start a separate historical publish/database for every agent. Use the existing backend scenarios as references and execute affected client contracts; rerun broader backend qualification only for an identified backend/shared change or an explicit gate.

## Implementation entry and future plans

WF-00, [WF-01](../superpowers/plans/2026-12-10-wf-01-workbench.md), WF-01A and WF-02 delivered scopes are closed; open platform and whole-gate qualification carries forward. [WF-01A](../superpowers/plans/2026-12-10-wf-01a-kgysoft-binding.md) records the local binding comparison. The retained WinForms helpers qualify the catalogue surface. WF-02 supplies the retained native session and typed read adapters. WF-03 adds the purchasing master-data views. Its scope and evidence record covers the native permissions, master-data save semantics, editor bindings and open qualifications. Historical implementation details remain in the [WF-00 detailed plan](../superpowers/plans/2026-12-10-wf-00-foundation.md). Subsequent detailed plans are written after relevant upstream qualification resolves actual APIs/toolchain constraints. Each must name planned files, concrete operations, behavior assertions, evidence paths and rollback/limitations relevant to its delta.

The Owner authorized the design dossier and subsequently instructed implementation of WF-00 and WF-01. Merge, distribution and deployment follow the authorization actually given for each action and [development workflow](../engineering/DEVELOPMENT_WORKFLOW.md). Do not interpret this roadmap as blanket authorization for production writes or releases.
