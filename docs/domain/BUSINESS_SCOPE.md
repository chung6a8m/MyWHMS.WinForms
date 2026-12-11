# Business scope and coverage register

Status: **PLANNED / CLIENT NOT_VERIFIED**. OWN-WF-05 requires eventual coverage of MyWHMS behavior; OWN-WF-06 starts with purchasing and receiving. This register is a source inventory and delivery map, not an implementation checklist marked complete.

Backend reference: `chung6a8m/MyWHMS@4609ccafcf424718c17a11169769c552f1392ed1`. Use its current first-party endpoint/domain contracts when implementing each increment. Some introductory backend documents retain historical planning language; reconcile them against the pinned endpoint/service code and accepted domain decisions. [Integration contract](../architecture/BACKEND_INTEGRATION.md) and [roadmap](../roadmap/ROADMAP.md).

## Product boundary

- Single company and multiple warehouses, matching the inspected backend. Do not introduce tenant switching or a new tenant-security model.
- The client presents existing workflows with Krypton/WinForms interaction patterns. It does not copy stock/valuation algorithms, SQL transactions or role-permission enforcement into client code.
- Client validation helps users correct inputs; server validation and state transitions remain authoritative.
- Full coverage is measured by available operations and their permissions, persisted results, reports and recovery behavior. Pixel parity with the web UI is not the acceptance criterion.
- Accounting journals, AR/AP accounting, new procurement policies, new stock policies or new offline synchronization workflows are not inferred from the phrase "full client".
- No durable offline draft store or restart restoration of unsaved data. This remains OWN-WF-03 B even after more business modules are added.

## First usable flow

The first business milestone is: sign in on Windows x64, work with purchasing master data, open several purchase orders in independent tabs, create/confirm an order, receive against its source lines, post the receipt and inspect the authoritative stock result. Include controlled errors and same-account session recovery while editors remain open.

### Master data required by purchasing (WF-03)

| Area | Required first-flow behavior | Scope note |
| --- | --- | --- |
| Warehouse | Authorized selection and required maintenance operations | Warehouse creation/update and grants follow server permissions; do not infer all-warehouse access from an empty grant list. |
| Product group, product | Browse/search and maintain the data needed by purchase lines | Keep product IDs separate from labels and preserve base-UOM rules. |
| Unit measure, product unit conversion | Select/maintain valid units and exact conversion values | Existing server snapshot/history restrictions apply to edits. |
| Vendor, vendor classification/contact records | Maintain vendor data needed by purchase orders | Shared master data has its native functional permissions; do not add artificial warehouse restrictions. |
| Tax and company display/currency settings | Read and, where authorized, maintain values needed for the first flow | Singleton/company and existing-history restrictions remain server-owned. Full settings UX completes in WF-09. |
| Document numbering | Display server-issued numbers and expose relevant existing read-only views | Do not allocate a final document number in the client or invent sequence-edit endpoints. |

A prepared backend trial can supply initial accounts, grants and company configuration before the desktop administration screens exist. Record this as a prerequisite of the early slice, not full desktop administration coverage. Use non-production trial data; the documentation commit creates no account or environment.

### Purchase order (WF-04A)

Use the native action set `List`, `Retrieve`, `Create`, `Update`, `Confirm`, `Cancel`, `Close` [S02]. The inspected order states are Draft, Confirmed, Closed and Cancelled. Keep the server's saved revision and stable line identity. Save and refresh form one controlled editor operation; a successful save followed by a failed refresh must not cause another Create/Update.

Confirmation requires a clean saved draft. It freezes the commercial facts used by receipt allocation. The inspected purchase service permits Cancel from Draft/Confirmed only when no receipt is Posted. Close requires a Confirmed order with at least one Posted receipt and preserves its posted fulfillment. Both reject pending Draft/Confirmed receipts. Do not invent a client-only reopen action. Show received and unfulfilled quantities/amounts from the server detail contract [S02, S03].

### Purchase receipt and stock inquiry (WF-04B)

Select a current eligible purchase order, load its source lines and retain source PO line IDs. A receipt line is not a free-form product line. Parent changes must handle unsaved edits and retire the previous asynchronous lookup before new results can be applied. A source-line option must belong to the current parent, even if an old label remains visible in the editor.

Implement native receipt save, confirm, cancel, post, reverse and command inspection [S02]. Preserve the server's allowed state graph, remaining quantity checks and one-line-per-source-line rule. Receipt confirmation captures the entered UOM facts; posting returns authoritative allocated acquisition amounts. A new reversal requires the PO to remain Confirmed/open. Reversal is whole-operation and subject to backend dependency, valuation and receipt-order rules; historical exact retry is distinct from initiating a new reversal [S02, S03, S04].

Use the existing report contract for authorized stock inquiry. Reconcile quantity and acquisition amount against independent fixture expectations during qualification. Displayed rounded unit cost must not be multiplied back into the acquisition amount. Do not invent transaction-level client bookkeeping to compensate for a failed UI request [S04, S05].

## Eventual feature coverage

Every row starts **PLANNED / NOT_VERIFIED**. At implementation entry, expand the row into action/permission cases and cite the exact backend version used. A first slice does not silently close a row's later operations.

| Capability | First-party source surface inspected | Roadmap owner | Required coverage boundary |
| --- | --- | --- | --- |
| Product/group, UOM/conversions, warehouse | `Modules/MasterData` | WF-03; residual master data completed with WF-07/WF-09 | List/retrieve/authorized maintenance, lookup behavior, field precision and existing-history restrictions. |
| Vendor/category/group/contact | `Modules/MasterData` | WF-03 | Master-left/detail-right pattern and purchasing references. |
| Customer/category/group/contact | `Modules/MasterData` | WF-07 | Corresponding sales references and functional permissions. |
| Purchase orders and receipts | `Modules/Purchasing` | WF-04A / WF-04B | Complete native action sets, fulfillment, receipt amounts, shared reversal/recovery. |
| Sales orders and deliveries | `Modules/Sales` | WF-07 | Native state graph, reservation/fulfillment interactions, delivery posting and reversal; no independent client stock calculation. |
| Warehouse transfers | `Modules/Transfers` | WF-08 | Dispatch, in-transit and receipt flows, both-warehouse scope, applicable reversal and recovery. |
| Stock adjustment and scrap | `Modules/Adjustments` | WF-08 | Supported kinds and permissions from the actual endpoint/service contract. |
| Stock counts | `Modules/StockCounts` | WF-08 | Counted/book quantity, confirmation snapshot, posting eligibility and variance results. |
| Purchase/sales returns | `Modules/Returns` | WF-08 | Reference effective source movements, remaining return capacity and backend correction dependencies. |
| Stock inquiry | `Modules/Reports/WarehouseReportEndpoint.cs` | WF-04B | Authorized Stock report options/list and exact display values. |
| Movements, transactions, purchasing/sales reports, dashboard | `Modules/Reports` | WF-09 | Filters, paging, totals, authorized exports and separately qualified print delivery. |
| Document Excel and print | `Modules/Reports/WarehouseDocumentExportEndpoint.cs` and print pages | WF-09; extend earlier only for a documented first-flow need | Existing export permission, document revision/source binding and precise values. Do not claim browser-cookie sharing with the desktop. |
| Warehouse attachments | `Modules/Attachments` | WF-09 | Owner-record selection, list/upload/download/remove, same-account and current warehouse checks. |
| Company settings, tax, numbering | `Modules/Settings` | WF-03 prerequisites / WF-09 full UI | Respect actual maintenance/read-only actions; no generic CRUD assumption. |
| Users, roles, user roles, role/user permissions | `Modules/Administration` | WF-09 | Existing administrative actions and native permission rules; no UI-only authorization. |
| Warehouse grants | `Modules/WarehouseSecurity` | WF-09 | Native grant administration, explicit all-warehouse semantics and revocation behavior. |
| Languages/translations, profile/account utilities, personal Todo | `Modules/Administration`, `Membership/PersonalProfile`, `Todo` | WF-09 | Inventory actual first-party actions; personal ownership and revision semantics are feature-specific. |

## Coverage tracking rule

[WF-09 coverage ledger and evidence](../acceptance/evidence/WF-09.md#coverage-ledger) records the current desktop entry points, permissions, endpoint contracts and outstanding first-party surfaces for reporting, administration and support. [WF-09 closeout](../acceptance/evidence/WF-09.md#closeout--2026-12-11-asiabangkok) records the Owner-accepted delivered scope; it is not a claim of full client parity.

For each delivered feature record: endpoint/page reference, request/response contract, functional permission, warehouse/ownership scope, concurrency/command identity, desktop entry point, validation, print/export/download path if applicable, acceptance IDs and tested client/backend SHAs. Mark a feature `BLOCKED` if a required authorized JSON/file interface is absent. A web-only fallback can be a documented interim limitation, but is not final full-client acceptance.

Do not map every backend page to a new Form automatically. Shared catalogs can use master/detail pages; documents use independent editor tabs; reports and administration use appropriate read-only lists and input panels. Keep domain-specific state commands visible and distinct from ordinary Save.

## Scope acceptance and limits

The purchasing slice is accepted only when a permitted user completes it against the qualified backend and representative denied/stale/session/error paths preserve the agreed behavior. The central `WF-BIZ-*`, `WF-API-*`, `WF-REC-*` and editor gates provide cases; WF-05 performs the integrated qualification. Backend historical PASS records can inform scope/provenance, but are not execution evidence for this client.

Full coverage remains open until every applicable register row has implemented desktop behavior or an explicit Owner-approved scope change. WF-06 packaging or a successful first purchasing trial does not close eventual feature parity. See [acceptance matrix](../acceptance/ACCEPTANCE.md).

## Pinned sources

- S01: [Backend domain overview](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/docs/domain/DOMAIN_OVERVIEW.md), [first-party Modules tree](https://github.com/chung6a8m/MyWHMS/tree/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules).
- S02: [Purchasing endpoints](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/PurchasingEndpoints.cs), [purchase service contracts](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/Services/PurchaseContracts.cs), [purchase order transitions](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/Services/PurchaseOrders.cs), [receipt transitions/allocation](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/Services/PurchaseReceipts.cs).
- S03: [Purchasing details](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/PurchasingDetails.cs), [document lifecycle](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/docs/domain/DOCUMENT_LIFECYCLE.md).
- S04: [Purchase receipt entry/amount contract](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/docs/domain/PURCHASE_RECEIPT_ENTRY.md).
- S05: [Warehouse report endpoint](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Reports/WarehouseReportEndpoint.cs), [report contracts](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Reports/WarehouseReportContracts.cs).
- S06: [Security architecture](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/docs/architecture/SECURITY_ARCHITECTURE.md).
