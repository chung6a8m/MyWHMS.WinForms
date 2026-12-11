# Backend integration contract

Status: design baseline with the WF-02 client transport/session/read adapters and WF-03 purchasing master-data adapters. See [WF-02 evidence](../acceptance/evidence/WF-02.md) and [WF-03 closeout](../acceptance/evidence/WF-03.md#closeout--2026-12-11-asiabangkok) for executed scope and remaining gates. Applies to OWN-WF-01, 02, 03, 05 and 06 in [Owner decisions](../decisions/OWNER_DECISIONS.md).

Inspected backend: `chung6a8m/MyWHMS`, commit `4609ccafcf424718c17a11169769c552f1392ed1` on 2026-12-10. This is a source-contract baseline, not proof that a WinForms adapter has been executed. Preserve both backend and client tested SHAs in future receipts. [Source provenance](../references/SOURCE_PROVENANCE.md).

## Boundary and current capabilities

MyWHMS is a single-company, multi-warehouse Serenity application. The desktop client owns presentation and in-process editor state. The backend owns authorization, warehouse scope, durable documents, numbering, revision checks, stock movements, valuation and business transitions. Do not reference its `net10.0` web project from `net48`, connect the desktop directly to business SQL, or recreate posting services locally.

Existing native JSON endpoints can be consumed through typed HTTP adapters. The examined first-party tree and Startup did not reveal a dedicated JWT/refresh-token flow, native-client registration, OpenAPI document, C# SDK or version-discovery endpoint. These are scoped audit findings, not claims about all future releases. Do not require such infrastructure merely to start the independent client. Backend changes, when an actual contract gap is found, belong in a separate reviewed backend increment.

Use planned seams such as `ISessionService`, `IPurchaseOrderClient`, `IPurchaseReceiptClient`, `ILookupClient` and a shared transport. The API layer translates native envelopes and endpoint-specific values into application-facing results; a Form must not construct cookie headers, HTTP paths or raw Serenity requests. These names describe design seams, not implemented classes.

## Session ownership and sign-in

One live server/account context is shared across the Workbench. Each context owns its `HttpClientHandler`, `CookieContainer`, HTTP client and synchronization state. Changing server/account creates a new context and invalidates old asynchronous work; it must not retarget an existing dirty editor. Keep passwords and authentication cookies in memory only. Do not serialize a CookieContainer for session reuse across application restarts.

The backend's non-browser C# HTTP harness already shows a compatible protocol [B02]:

1. Obtain the native antiforgery cookie for the configured server, using the account entry flow.
2. Submit native `/Account/Login` with username/password and `X-CSRF-TOKEN` derived from `CSRF-TOKEN`.
3. Confirm the authenticated identity and refresh antiforgery for that identity. `/Account/SessionStatus` exposes an explicit refresh mechanism [B03].
4. Bind protected service requests to the verified account using `X-MyWHMS-Account`, while authentication continues to come from the cookie.
5. Refresh authorization and warehouse context for that same verified account before enabling its protected operations.

The harness demonstrates source feasibility; its modern .NET code is not a `net48` implementation template. Qualify equivalent `net48` HTTP, serializer and cookie behavior in WF-02. Keep automatic service redirects disabled so a login HTML response or unexpected redirect cannot be misreported as a successful business JSON result. Use HTTPS for deployed servers; any local HTTP trial must be explicitly configured and scoped to that trial. Never disable certificate validation.

`GET /Account/SessionStatus` accepts `refreshToken`, `refreshAuthorization` and `refreshWarehouseScope`. It returns `UserId`, available ticket timestamps, `AccountInactive`, and requested context. `UserData`, `DeniedServiceActions` and readable `Warehouses` are populated only for a matching expected account with a live ticket [B03]. `DeniedServiceActions` is an aid to UI command availability, not a complete authorization oracle for parameterized routes. The server remains authoritative on every call.

The inspected server uses a 30-minute sliding ticket. Passive session-status checks intentionally do not renew it [B01, B04]. Coalesce concurrent refresh checks from multiple tabs. Do not turn background lookups or polling into an invented keep-alive policy. Session validity, network reachability and effective authorization are separate states. A failed network check must not erase the editor or be presented as an invalid password.

## HTTP and service outcome mapping

Read the status, content type, native `Error.Code`, relevant session header and expected endpoint contract together. Never rely on localized message text alone.

| Observed outcome | Client behavior |
| --- | --- |
| HTTP 401 with `NotLoggedIn` | Suspend protected operations, retain editor RAM and request same-account recovery. |
| HTTP 401 plus `X-MyWHMS-Session-Error: AccountInactive` | Lock the context as deactivated; retain protected content obscured in RAM and do not retry the rejected write. |
| HTTP 409 with `AccountChanged` | Isolate the previous account's editors and operations. Never submit them under the new principal. |
| HTTP 400 with `AntiforgeryRejected` | Report an antiforgery/session-context failure. Permit a bounded context/token refresh; require an explicit subsequent user command, not automatic mutation replay. |
| Native `AccessDenied`, warehouse denial or authorized not-found semantics | Refresh command availability/scope as appropriate. Preserve user-entered values without presenting unauthorized lookup choices or bypassing the server check. |
| Validation or stale revision | Keep the attempted edit in RAM, show the structured error, then offer a controlled reload/compare path. No silent last-write-wins behavior. |
| Rate limiting or busy response | Respect the server response and present a bounded retry opportunity. Do not silently loop a mutation. |
| Timeout, connection loss, cancellation after dispatch, unexpected acknowledgement | Mark the write outcome uncertain. Use [Recovery contract](../engineering/RECOVERY_CONTRACT.md). |

These status semantics are grounded in the native session filter and contract [B04, B05]. Unrecognized error shapes remain an integration failure with redacted diagnostics; do not classify them as successful saves.

## First slice: purchasing endpoint inventory

All actions below use POST JSON under the indicated service family, including list/retrieve/inspection. HTTP verb alone is therefore insufficient to classify retry safety [B06].

| Service family | Existing actions | Client increment |
| --- | --- | --- |
| `/Services/Purchasing/PurchaseOrder/` | `List`, `Retrieve`, `Create`, `Update`, `Confirm`, `Cancel`, `Close` | WF-04A |
| `/Services/Purchasing/PurchaseReceipt/` | `List`, `Retrieve`, `Create`, `Update`, `Confirm`, `Cancel`, `Post`, `Reverse`, `InspectPost`, `InspectReverse` | WF-04B |
| `/Services/Reports/WarehouseReport/` | `Options`, `List`, `Dashboard`, `Export` | Stock inquiry in WF-04B; wider reports in WF-09 |

Map each action and response separately. The endpoint permission attributes are the source for functional requirements; warehouse membership is still checked in the backend. List and lookup filtering does not authorize a later write.

### Purchasing wire representation

The following is specific to the inspected purchasing contracts, not a universal rule for every backend entity [B06, B07, B08]:

| Field/context | Wire representation | Adapter requirement |
| --- | --- | --- |
| Existing document `Id` / `Revision` | Positive integer strings | Preserve exact values; update/transition use the saved revision. |
| Create header `Id` / `Revision` | Both absent/null | Do not send a draft GUID or zero as a persisted ID. |
| Receipt source `PurchaseOrderId` | Positive integer string | Bind to the actual source order; do not infer it from a display number. |
| PO/receipt own `LineId` | Client-supplied positive integer string | Generate a stable positive identity for a new own line, independent of grid index and without reusing an existing live line's identity; preserve it on updates. Do not wait for the server to assign it. |
| Receipt source `PurchaseOrderLineId` | Existing source PO line's positive integer string | Copy the exact identity of the selected current PO line. Never generate this source reference or substitute the receipt's own `LineId`. |
| PO `WarehouseId`, `VendorId`, optional `TaxId`; line product/UOM | Integer fields | Preserve the selected entity identity separately from its display name. |
| Quantity and PO unit price inputs | Invariant decimal strings | No group separators, comma decimal separator, exponent or conversion through `double`. The inspected parser bounds integer digits to 13 and fractional digits to 6. Apply domain rules after lexical validation. |
| Request `OrderDate` / `DocumentDate` | `yyyy-MM-dd` strings | Treat as business dates; do not shift through UTC/local time conversion. |
| PO/receipt Row date responses | Backend Row `DateTime` serialization | Qualify actual JSON fixtures; do not assume every response date is emitted with the same date-only shape as requests. |
| Command response `State` | Numeric lifecycle value | Map the correct domain's states; order and inventory-document enums are different. |
| Receipt operation request / response | Request `OperationId` is a GUID; optional `Reason`; response includes optional `OperationId` and `Replayed` | Preserve the original operation tuple for qualified exact retry; inspect the endpoint's action-specific reason rules. |
| Receipt post result `Amounts[].Amount` | Six-decimal invariant strings | Display the committed amount returned by the server; do not recalculate it from rounded unit cost. |

The WinForms editor can use `decimal` for exact editable numeric values. Keep UI parsing/formatting culture at the view boundary and wire formatting in the adapter. A value that exceeds the contract must produce validation; do not round it silently before sending. Keep dates compatible with `net48`; do not copy a backend `DateOnly` dependency into the desktop project.

PO Retrieve returns `Entity`, `Lines` and `HasOpenReceipts`. Receipt Retrieve returns `Entity`, `Lines` and `OrderOpen`. They are not interchangeable with a generic `RetrieveResponse<Row>`. Preserve optional snapshot fields and distinguish missing values from numeric zero [B08].

### Receipt source and valuation constraints

A receipt references a purchase order and its current eligible source lines. Its input carries source PO line identity, UOM and quantity; an arbitrary product selection is not a substitute. Changing the parent order must protect edited lines and retire outstanding source lookups. The existing purchase flow supports one receipt line per source order line; the server determines allowed remaining quantity and conversion [B06, B09].

Confirmation freezes source facts/conversions. Posting allocates the authoritative acquisition amount under backend transaction locks using cumulative line allocation. Preview totals are not a committed allocation. Keep frozen tax/currency and stock-valuation decisions on the server. The desktop must not derive the ledger amount by multiplying a rounded displayed unit cost [B09].

Purchase-order Cancel and Close have different eligibility. Cancel accepts Draft/Confirmed orders without a Posted receipt; Close requires a Confirmed order with a Posted receipt. Both reject pending Draft/Confirmed receipts. A new receipt reversal requires an open Confirmed PO in addition to the stock/dependency/latest-effective checks. Qualify these endpoint-specific transitions; generic lifecycle descriptions must not broaden them [B09].

## Master data and lookup integration

Master-data services commonly expose native `ListRequest`, `RetrieveRequest` and `SaveRequest<Row>` envelopes. They are not the purchasing document contract. Do not add a document-style `Revision` property to all entities or promise optimistic concurrency for a Row that does not expose such a contract. WF-03 records each adopted entity's native contract [B10] in its [scope and evidence](../acceptance/evidence/WF-03.md). Changed-field updates do not add a revision predicate or a durable write-inspection identity. Preserve validated write acknowledgements through same-account authorization refresh using `NativeSession.WriteAsync`, but require current authorization for subsequent detail reads and reject obsolete read projections. A read-only comparison of an uncertain ordinary master-data write does not prove its specific outcome; keep the original tuple and close/replay guard until resolution. Future purchasing document actions must retain their own revision and recovery contracts.

The web purchasing UI uses a mixture of authorized service lists and native lookup scripts [B11]. WF-02/03 must prove a structured JSON lookup path with the permissions intended for business users. Replacing a lookup with a `List` that demands broader privileges is not acceptable. Do not download and evaluate JavaScript lookup scripts, scrape Razor HTML into data, use an administrator identity to populate a cache, or query SQL as a shortcut. If the existing authorized JSON surface cannot supply required data, record the exact gap and add a narrowly scoped backend endpoint in a separate increment.

Search, paging and stable sorting belong in the service contract. Cancel superseded searches and ignore stale results. Refresh lookup data after account/scope changes; a cached display label is not authority to submit that entity. Local in-session lookup caches are allowed, but no offline synchronization database or persistent business-data cache is part of this baseline.

## Reports, files, exports and full coverage

`WarehouseReportRequest` has `Report`, warehouse/date filters, `ContainsText`, `Skip` and `Take`; its response includes columns, string-valued rows, `HasMore`, currency and display precision [B12]. Initial stock inquiry uses the supported `Stock` report shape. Additional report keys observed in source include `Movements`, `Transactions`, `Purchasing` and `Sales`; qualify each before adding its UI.

Existing report and document Excel actions enforce export permissions in addition to viewing permissions [B13]. Reuse an authorized server export where that is the existing contract. MiniExcel handles client-side file processing only where the feature's authorization/data contract allows it; it must not become a path around export permissions. Preserve exact identifiers and amounts when Excel numeric cells cannot represent them.

Print pages, authenticated downloads, uploads and administration must be mapped independently as the [business coverage register](../domain/BUSINESS_SCOPE.md) expands. A link opened in a system browser does not inherit HttpClient cookies. Do not claim print/download parity until a concrete authenticated delivery strategy is qualified. Prefer existing server-produced content; any embedded viewer or new render dependency is a separate documented technical choice, not an assumed package in this baseline.

## Compatibility and acceptance

Until the backend exposes a negotiated API version, compatibility is an explicit tested pairing: client version/commit, backend commit/build, relevant endpoint-contract snapshot and test evidence. Do not pretend an API discovery call already exists. Unexpected or incompatible response shapes disable the affected command with a useful message; do not silently guess another contract.

WF-02 owns the session and transport foundation; later increments add endpoint-specific contract tests. The central matrix owns `WF-API-01` through `WF-API-10`; recovery owns `WF-REC-*`, purchasing owns `WF-BIZ-*`. All start **NOT_VERIFIED**. Existing backend tests provide scenario/source evidence, not client execution receipts. See [acceptance](../acceptance/ACCEPTANCE.md) and [testing policy](../engineering/TESTING_CI_POLICY.md).

## WF-02 operator surface and adopted endpoints

Set `Server.BaseUrl` in `%LOCALAPPDATA%\MyWHMS.WinForms\client.settings.json`, then restart the client. For example, the file can contain `{"Server":{"BaseUrl":"https://mywhms.example/"}}`. Use HTTPS for a deployed server and an explicit loopback URL for a local HTTP trial. The **Kết nối MyWHMS** Ribbon action opens sign-in, the effective readable warehouse list, explicit permission and token refresh, and local sign-out. Local sign-out disposes the session’s cookie jar and retires its account binding. The workbench catalogue still uses its own in-memory sample data.

| Adapter | Adopted route and contract |
| --- | --- |
| Session | `GET Account/Login` for the anonymous antiforgery pair, `POST Account/Login` with the antiforgery header, and `GET Account/SessionStatus` for identity and context. Full refresh supplies `refreshToken`, `refreshAuthorization` and `refreshWarehouseScope` and must return a usable request token for the authenticated account. The native Login endpoint validates the expected account on same-account recovery. [AccountPage](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Membership/Account/AccountPage.cs) |
| Warehouse lookup | `POST Services/MasterData/Warehouse/List` with `ColumnSelection=5`, stable name/ID ordering, and bounded search/paging. The warehouse Row uses `Warehouse:View` for both read and service lookup. The ListHandler applies the backend warehouse-scope filter. [Warehouse Row](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/MasterData/Warehouse/WarehouseRow.cs) · [ListHandler](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/MasterData/Warehouse/RequestHandlers/WarehouseListHandler.cs) |
| Vendor, product and UOM lookup | The three corresponding `Services/MasterData/*/List` routes use `AuthorizeList`. Each Row declares `MasterData:Read` for read, service lookup and web lookup script. The client sends the same bounded selection and explicitly includes the vendor/product number and product base UOM used by the purchasing flow. [Vendor](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/MasterData/Vendor/VendorRow.cs) · [Product](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/MasterData/Product/ProductRow.cs) · [UOM](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/MasterData/UnitMeasure/UnitMeasureRow.cs) |
| Report | `POST Services/Reports/WarehouseReport/List` with the Movements filters uses date-only invariant strings. The result keeps the server’s string-valued numeric cells and nulls. `POST Services/Reports/WarehouseReport/Export` with `Report=Stock` expects an XLSX attachment and adds the server’s export permission to the report’s read permission. [WarehouseReportEndpoint](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Reports/WarehouseReportEndpoint.cs) |
| Purchase-order Excel | `POST Services/Reports/WarehouseDocumentExport/PurchaseOrder/DetailExcel` carries the exact positive integer-string `Id` and `Revision` and expects an XLSX attachment. [WarehouseDocumentExportEndpoint](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Reports/WarehouseDocumentExportEndpoint.cs) |
| Attachment download | `GET Services/Attachments/WarehouseAttachment/Download?id={guid}` carries the cookie and account header. The backend checks the document owner and its warehouse scope. The client accepts PDF, PNG, JPEG, DOCX and XLSX attachment responses up to 10 MiB. [WarehouseAttachmentEndpoint](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Attachments/WarehouseAttachmentEndpoint.cs) |

Scope/permission denial or an incompatible full context response retires the current snapshot until explicit recovery. Connection failures and timeouts retain the previous context. Each feature caller owns its selection/request cancellation and must pass the snapshot that authorized its input. Full refresh replaces that snapshot, while same-account sign-in retains the session binding. A passive check makes no refresh request, and an explicit refresh can be queued behind it. The current adapters do not replay failed requests.

Attachment upload belongs to WF-09 and requires the native multipart contract and a feature-owned uncertain-outcome path. Print rendering also remains in the relevant output increment. The warehouse report print controller uses page authorization, while the parameterized document print controller checks the current principal in the action and lacks the shared account-binding filter used by qualified service downloads. Bind any future print path to the expected account before treating it as a transport-supported operation. [WarehouseReportPrintPage](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Reports/WarehouseReportPrintPage.cs) · [WarehouseDocumentPrintPage](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Reports/WarehouseDocumentPrintPage.cs)

## Primary source map

All links are pinned to the inspected backend SHA.

- B01: [Startup: cookie, antiforgery and passive-ticket rules](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Initialization/Startup.cs).
- B02: [Existing C# HTTP session helper](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/tests/masterdata/Http/Program.cs).
- B03: [AccountPage.Session](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Membership/Account/AccountPage.Session.cs).
- B04: [SessionRequestFilter](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Common/Authentication/SessionRequestFilter.cs).
- B05: [WHMS-UX-01 session contract](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/docs/engineering/WHMS-UX-01-SESSION.md).
- B06: [PurchasingEndpoints](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/PurchasingEndpoints.cs).
- B07: [PurchasingRequests](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/PurchasingRequests.cs).
- B08: [PurchasingDetails](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/PurchasingDetails.cs), [PurchaseOrderRow](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/PurchaseOrderRow.cs), [PurchaseReceiptRow](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/PurchaseReceiptRow.cs).
- B09: [PurchaseContracts](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/Services/PurchaseContracts.cs), [PurchaseOrders](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/Services/PurchaseOrders.cs), [PurchaseReceipts](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/Services/PurchaseReceipts.cs), [receipt amount/source contract](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/docs/domain/PURCHASE_RECEIPT_ENTRY.md).
- B10: [Representative Customer endpoint](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/MasterData/Customer/CustomerEndpoint.cs), [Customer Row](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/MasterData/Customer/CustomerRow.cs).
- B11: [PurchaseOrderDialog lookup usage](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/PurchaseOrderDialog.ts), [PurchaseReceiptDialog source-line handling](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/PurchaseReceiptDialog.ts).
- B12: [WarehouseReportContracts](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Reports/WarehouseReportContracts.cs), [WarehouseReports](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Reports/WarehouseReports.cs).
- B13: [WarehouseReportEndpoint](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Reports/WarehouseReportEndpoint.cs), [WarehouseDocumentExportEndpoint](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Reports/WarehouseDocumentExportEndpoint.cs).
