# Editor, session and command recovery

Status: **DESIGN BASELINE / NOT_VERIFIED**. This contract implements the limits of OWN-WF-03 B and the update behavior of OWN-WF-08 A. Read [Owner decisions](../decisions/OWNER_DECISIONS.md), [backend integration](../architecture/BACKEND_INTEGRATION.md) and [Workbench patterns](../ui/WORKBENCH_PATTERNS.md).

## Storage and ownership boundary

Unsaved edits remain only in the live process. Do not add an autosave database, JSON draft folder, offline mutation queue, serialized editor payload in layout, or persisted authentication-cookie file. Do not emit full request/response bodies or passwords to logs. Log only the minimal redacted diagnostics needed to identify the operation class and failure, without making logs a replay store.

The live editor is bound to server profile, verified account, document type and document/draft identity. The submitted-operation record is bound to that same context. A server/account change invalidates pending asynchronous UI results and isolates the old editors. UI caches and labels cannot transfer authority between contexts.

Persistent settings, layout geometry, language/theme preferences and bounded redacted logs are allowed. They must not reconstruct a lost unsaved editor. This baseline also keeps the actionable original tuple of an uncertain command in RAM only; durable operation journaling is not silently introduced as an exception.

## Separate editor state from operation outcome

Maintain two explicit dimensions rather than one ambiguous `IsBusy` flag:

| Dimension | States to represent | Meaning |
| --- | --- | --- |
| Editor | Clean, Dirty, Busy, Suspended | Whether local inputs differ from the last acknowledged/saved snapshot, are temporarily locked, or await session/network recovery. |
| Submitted operation | None, InFlight, OutcomeUnknown, Reconciling, Resolved | Whether a dispatched server operation has a known authoritative outcome. |

Names can be adapted to the code, but their distinctions must remain testable. Preserve the last saved revision separately from the edited values. Keep line identities stable through sorting, insertion and removal. A cancellation token or disconnected socket does not prove that a backend transaction rolled back.

## Ordinary editing and saving

1. Validate the current inputs without modifying their values to make validation pass. Confirm that the live session/account and current permissions permit the intended action.
2. Capture the submitted snapshot and saved revision. Prevent simultaneous edits that could make the acknowledgement apply to a different local state; keep the UI responsive and show what is in progress.
3. On an accepted business acknowledgement, record the returned document ID/revision/result. Refresh detail data and applicable list rows.
4. If the acknowledgement is known successful but the refresh fails, retain that knowledge and the editor snapshot. Offer a read refresh; do not repeat Create/Update merely because the read failed.
5. If a definite validation or revision error is returned, preserve the attempted inputs. A reload/compare choice must not silently overwrite them.
6. If dispatch occurred and the response cannot establish the outcome, enter `OutcomeUnknown`. Ordinary Create/Update/Confirm/Close endpoints must not inherit stock-operation replay guarantees they do not expose.

For a lost acknowledgement on Create, the document ID might not be known. A matching row found by number/date/text is not automatically proof that it is the same request. The current backend contract may leave an operator reconciliation limitation. Present that limitation, preserve live input, and do not automatically create a second document. A stronger idempotency/discovery contract requires a separate backend change, not a heuristic hidden in the client.

## Session expiry, revocation and account change

- Network failure: retain editor and pending-operation RAM; show connection state separately from authentication state.
- Expired session: suspend protected commands and offer native same-account sign-in. Coalesce concurrent recovery requests from different tabs.
- Successful same-account recovery: refresh CSRF, effective permissions and applicable warehouses before re-enabling controls; preserve authorized selections and focus where possible.
- Changed account: obscure/isolate the previous account's content; never relabel its editor or pending command with the new account.
- Revoked permission, warehouse scope or inactive account: lock the affected action/content and explain the current restriction. An inability to inspect an earlier command is not evidence that it failed or succeeded.
- Passive checks do not keep the session alive. Do not repeatedly replay the failed mutation to discover whether authentication recovered.

The existing backend session contract already distinguishes 401 authentication/inactive, 409 account change, 400 antiforgery and ordinary authorization failures [R01]. The client must preserve these distinctions on `net48`.

## Qualified stock-operation recovery

For receipt Post/Reverse, the inspected backend exposes `InspectPost`/`InspectReverse` and a durable server operation identity [R02]. Before first dispatch, keep an immutable in-memory record containing at least the server/account binding, action/document identity, original input revision, operation GUID and the original action-specific inputs (for example the normalized reversal reason). Each endpoint must define its exact tuple; do not add or omit fields based on another document's shape.

The business user initiates the initial operation. After an uncertain outcome, expose **Check outcome**. Inspection and any exact retry still require current authorization and warehouse scope. Do not create a new GUID simply because the network failed.

| Inspection outcome | Client behavior |
| --- | --- |
| `Committed` | Explain that the original command committed. Reconcile the historical command result with a separate current-state read; a later reversal can make the current document state different. Do not post a second operation. |
| `Conflicted` | Retire the old action as non-replayable after the authoritative inspection result; reload relevant state and show the conflict. A replacement is a new explicit user intent after current eligibility checks. |
| `Unknown` | This is not a rollback receipt. Keep the tuple and allow an explicit exact retry only under the endpoint's original-identity/revision contract. Preserve the tuple through any new transport failure. |
| Busy, unauthorized, unavailable, invalid response or transport error | Keep the unresolved tuple in RAM. Explain why reconciliation is incomplete; do not infer a result. |

Inspection itself uses POST in the current backend. Classify it as an endpoint-specific read/coordination action rather than treating every POST alike. A valid negative business response to an original stock command can still require inspection before retiring its tuple; follow the source contract rather than parsing a localized message [R03].

All result updates must verify that the original editor/context still owns the request. A late response from another tab selection, retired lookup or previous account must not replace the current editor's state.

## Closing, application exit and updates

| Condition | Normal close/exit/update behavior |
| --- | --- |
| Clean editor, no outstanding operation | Close and dispose the editor scope. |
| Dirty editor, no outstanding operation | Offer Save / Discard / Cancel. Failed Save leaves the editor open and intact. |
| In-flight request | Wait for completion or cancel waiting while keeping the editor open; cancellation must not be labeled server rollback. |
| Uncertain submitted operation | Keep the normal close/update action pending or cancel it until outcome reconciliation completes. Do not offer an ordinary Discard action that erases the submitted-operation record. |
| Lost permission prevents inspection | State the blocker and keep the old context isolated. Do not fabricate a successful reconciliation just to complete an update. |

The operating system can still terminate the process. The application must not claim that it can prevent every shutdown/crash or preserve RAM across one. This accepted limitation is different from silently discarding unresolved state during a normal application-controlled update. See [distribution/update contract](DISTRIBUTION_UPDATE.md).

## Unexpected process loss and cold start

After crash, forced termination, power loss or restart, unsaved edits and in-memory pending tuples may be gone. The application starts a new authenticated context and reads authoritative server state. Do not resurrect payloads from logs/layout, guess an old operation GUID, or automatically repeat a lost mutation.

A current-state read can show persisted document facts; it does not necessarily reconstruct the exact historical outcome of an unrecorded request. When the user cannot establish that outcome, provide a clear reconciliation limitation. A future request for durable cross-restart recovery must specify the minimum stored data, ownership, protection, retention and interaction with OWN-WF-03; it is a separate scope change.

## Qualification cases and evidence

The central acceptance matrix owns `WF-REC-01` through `WF-REC-10`. Cover transient failures, same-account recovery, account/scope change, exact tuple retention, the three inspection outcomes, unknown ordinary saves, close/update guards, crash/no-disk-recovery, data leakage through allowed settings/logs and cancellation semantics. API and business tests use a disposable backend fixture with a separately recorded backend SHA.

Exercise the behavior through the actual editor/session integration in WF-05, while implementing its foundational rules during WF-01/02 and each document increment. Unit-state-machine tests alone do not qualify WinForms focus, dialog ownership or process shutdown. Do not broaden testing to unrelated backend groups without impact analysis. All runtime claims remain **NOT_VERIFIED** until supported by executed receipts. [Acceptance](../acceptance/ACCEPTANCE.md) and [testing policy](TESTING_CI_POLICY.md).

## Pinned sources

- R01: [MyWHMS session recovery contract](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/docs/engineering/WHMS-UX-01-SESSION.md), [session filter](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Common/Authentication/SessionRequestFilter.cs).
- R02: [Document lifecycle and operation inspection semantics](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/docs/domain/DOCUMENT_LIFECYCLE.md), [PurchasingEndpoints](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Purchasing/PurchasingEndpoints.cs).
- R03: [Stock operation response/rejection marker](https://github.com/chung6a8m/MyWHMS/blob/4609ccafcf424718c17a11169769c552f1392ed1/src/MyWHMS.Web/Modules/Common/CommercialDocuments/StockOperationStatusResponse.cs).
