# Workbench and editor patterns

Status: **DESIGN / NOT_VERIFIED**. Read [Owner decisions](../decisions/OWNER_DECISIONS.md), [client architecture](../architecture/CLIENT_ARCHITECTURE.md), [Design System](UI_DESIGN_SYSTEM.md) and [recovery contract](../engineering/RECOVERY_CONTRACT.md). This document specifies reusable interaction behavior; it does not introduce a disk draft store.

## Shell and navigation

The default shell has navigation on the left, the central tabbed workspace, contextual actions and a compact status area. Auxiliary search/detail panels are opened when useful. Users can dock, pin, auto-hide, move or float auxiliary panels and reset the layout. Multi-window document detachment or unrestricted rearrangement of the entire shell is not required for the first purchasing flow.

Use one qualified Krypton docking/workspace composition and route actions to the active page's command context. Selecting a document tab updates its caption, contextual actions, permission/state indicators and busy status. A disabled Save command on one document does not disable another document's independent commands.

Persist only an allowlisted layout/settings schema: known panel keys, region/order, size, pin/auto-hide state, window geometry and theme preferences. Keep it scoped to the Windows account and appropriate server/account preference context. Do not serialize live pages, ViewModels, document contents, selection payloads, authentication cookies or a mutation queue.

For the initial baseline, reopening the application restores shell geometry/panel preferences and loads business records afresh after authentication. It does not reopen unsaved documents. Corrupt or obsolete layout data falls back to a usable default with an understandable message; offscreen floating windows are brought into the available work area. Unknown panel identifiers cannot instantiate arbitrary classes.

## Page identity and lifetime

| Page kind | Identity | Open behavior |
| --- | --- | --- |
| Module list | Server profile + authenticated account + module key | Focus the existing list page. |
| Saved document editor | Server profile + authenticated account + document type + document ID | Focus the existing editor; do not create competing editable copies accidentally. |
| New document editor | Server profile + authenticated account + document type + local draft GUID | Each explicit New command creates a distinct in-memory draft. |
| Auxiliary panel | Registered panel key in the active context | Show/focus the existing panel. |

A new document receiving a server ID updates the tab registry atomically after successful save/retrieve. Resolve a collision with an already open editor deliberately; never overwrite its unsaved state. Document IDs and draft GUIDs here are in-memory identity, not authorization to persist draft state.

Each page owns a DI scope or equivalent explicitly managed lifetime for its view, ViewModel, cancellation sources, subscriptions and temporary UI resources. Closing a page disposes them together. Completion of a cancelled or late read cannot update a closed or repurposed page. Cancellation of a dispatched write does not prove the server cancelled it.

## Master-data page

The left pane contains search/filter and a read-only TreeView or ListView. The right pane displays an independent editable snapshot of the selected record. Do not bind writable fields directly to the list's shared row object.

On selection change, first resolve the current editor's unsaved state. A rejected/cancelled switch leaves the original selection and editor active. Then load the requested entity with a request generation/context key; ignore a result that no longer belongs to the current selection. Preserve the search text and useful scroll position when refreshing a saved record.

Save validates client input, sends the typed request, handles server validation/authorization/concurrency according to that endpoint, and refreshes the authoritative snapshot. Update the list after success. Do not assume every master-data endpoint has the same Revision contract as business documents.

## Document page

A document-list tab opens complete document editors. Each editor contains header fields arranged using the input-layout pattern, an editable line grid, totals/status and contextual actions. Header and lines belong to the same editor state and save operation.

Keep an authoritative saved snapshot and a separate editable state in memory. `IsDirty` compares business values with that snapshot, including exact decimals and line identities. A successful save/retrieve replaces the saved snapshot and revision; validation or conflict preserves the user's edited values. Confirmation requires the editor to be clean and eligible under the backend contract; do not silently perform an extra save as part of a different business command.

While a save or state-changing operation is in flight, lock affected inputs and prevent duplicate submission for that document. Keep unrelated documents usable. An active cell must finish its validation/commit before creating the immutable request snapshot. A late response is applied only to the matching document/context and request generation.

## Document-line editing

Use KryptonDataGridView first with an application lookup cell/editor. Product/UOM lookup works inside the active grid editor; a separate line-entry panel is not the selected default. Popup search/results can extend beyond the cell as needed, but focus and commit remain bound to that cell and line.

Keep stable line identity independent of visible row index. A sort, insert, delete or refreshed lookup response must preserve the intended line. In the purchasing contract, the client supplies a positive own `LineId` for each new PO/receipt line and preserves it on updates; do not wait for the server to assign that identity. A receipt's `PurchaseOrderLineId` is copied from the selected existing source PO line and must never be newly generated. A separate UI-only key may be used for binding, but it does not replace either wire identity. During a save, the edit lock prevents new unsaved changes from racing the authoritative refresh; reconcile using the actual endpoint contract rather than a generic server-generated-line-ID assumption.

Display formats follow the UI culture. Numeric values and outgoing DTOs follow the backend's exact decimal contract. Do not pass through `double`, parse formatted cell text as invariant text, or round business input merely to fit a display format. Null, empty, zero and invalid text remain distinguishable where the field contract requires it.

### Keyboard contract

These are initial engineering interaction defaults; the qualified showcase records the precise behavior for each editor kind.

| Input | Expected behavior |
| --- | --- |
| Tab / Shift+Tab | Commit a valid cell and move to the next/previous editable target; validation keeps focus at the unresolved input. |
| Enter with lookup popup active | Commit the selected eligible entity, then return to the owning cell's navigation flow. |
| Enter in an ordinary line editor | Validate/commit and advance to the next editable target; do not trigger a second business save. |
| Esc with popup active | Close/cancel the popup and restore the pre-popup selection/value. |
| Esc while editing a cell | Cancel the current uncommitted cell edit; preserve other committed-in-memory edits in the document. |
| Ctrl+S | Invoke the active editor's Save command after pending cell validation; obey busy, permission and state rules. |
| Add/Delete line command | Explicitly act on the intended line; a text-editing Delete key must not unexpectedly delete a business line. |

The first baseline uses an explicit Add line action. At the end of existing lines, navigation must not silently manufacture an incomplete business line. If an automatic new-row interaction is later added, define and qualify its empty-row/save/cancel semantics.

No core operation depends exclusively on the mouse. Check focus restoration after popup closure, validation failure, tab switch and same-account session recovery. Avoid global shortcuts that consume normal text editing or IME input.

## Close, logout and update guards

| Current state | Requested close/navigation action |
| --- | --- |
| Clean, idle editor | Close/dispose normally. |
| Dirty, idle editor | Offer `Lưu`, `Bỏ thay đổi`, `Hủy`; Save must complete successfully before closing. |
| Save/command in flight | Wait for its disposition or cancel the close request; closing the UI does not cancel a committed backend action. |
| Outcome unknown after dispatch | Preserve the original live-session tuple and use the recovery contract; do not discard it silently to complete an update/close. |
| Session expired or account/scope inaccessible | Preserve values in memory, lock protected actions and require the appropriate session/context recovery. |

Application exit and Onova restart coordinate the guards across all open editors. Cancelling one guard cancels the requested exit/update. Avoid a chain of repeated dialogs: present affected editors, then focus the editor requiring action. A process crash or forced termination can still lose unsaved state; no restart recovery of editor memory is promised.

Logout/account/server switching must resolve the old context before opening work under another identity. Do not submit the former account's edited payload through a newly authenticated account. Restoration of permissions is confirmed by the server; local control visibility is not authorization.

## Acceptance mapping

[Acceptance](../acceptance/ACCEPTANCE.md) is the authoritative case register:

- **WF-UI-06/08/09/10:** dock/default/reset, unique pages, safe layout restore and disposal.
- **WF-EDIT-01/02/03:** independent master/detail snapshots, dirty navigation guards and isolated complete document editors.
- **WF-EDIT-04/05/06/07:** inline lookup, keyboard/focus, exact numeric validation and stable line identity.
- **WF-EDIT-08/09/10:** busy/request isolation, preserved input after errors and successful authoritative refresh with stale-result protection.

Session, network uncertainty, storage boundary and updating also require their dedicated integration/recovery cases. Unit tests of a ViewModel alone do not qualify native popup focus, rendering, keyboard routing or Designer behavior.
