# UI control policy

Status: **DESIGN / NOT_VERIFIED**. Governing decisions: BASE-03/05/06/07 and OWN-WF-02/04 in [Owner decisions](../decisions/OWNER_DECISIONS.md). See [Design System](UI_DESIGN_SYSTEM.md) and [reference provenance](../references/KRYPTON_REFERENCES.md).

## Selection order

For each visual requirement, use the following order and record an exception only when the preferred option cannot reasonably meet it:

1. A suitable control in the exact pinned Krypton Standard packages.
2. A small shared composite or documented extension built from those controls.
3. One specifically selected Extended Toolkit module whose version, dependency graph, license and net48/theme/DPI behavior have been qualified.
4. Native WinForms, with the reason and theme/DPI/keyboard handling documented.

The order is a selection rule, not a requirement to build a large custom wrapper before using an appropriate native infrastructure type. `BindingSource`, `BindingList<T>`, component containers, layout metadata and the UserControl base remain valid WinForms infrastructure. Do not ban the `System.Windows.Forms` namespace.

Never add an entire Extended/Ultimate package collection to obtain one control. Do not replace the approved package names with Lite, Canary or a different UI framework. Vendor-source modifications require a separate documented decision; implementing a custom grid cell/editor through supported extension points is ordinary application code.

## Default mapping

| UI need | Preferred choice | Conditions |
| --- | --- | --- |
| Main window and application dialogs | `KryptonForm` through a thin project base | Dpi convention and shared theme service. |
| Feature view | Project `AppUserControl` with themed Krypton content | UserControl is the WinForms base; no vendor type named KryptonUserControl is assumed. |
| Background/group/split region | `KryptonPanel`, `KryptonHeaderGroup`, `KryptonSplitContainer` | Choose the simplest container needed by the pattern. |
| Input field layout | `KryptonTableLayoutPanel` | Qualify the pinned API; use the documented transparent native exception when needed. |
| Text, selection, numeric/date input | Appropriate Krypton editor | Verify range, precision, null handling and keyboard behavior. A composite using KryptonTextBox is acceptable when a stock editor cannot preserve the required numeric semantics. |
| Hierarchical read-only records | `KryptonTreeView` | Preserve record identity; load/filter through scoped backend services. |
| Flat read-only records | `KryptonListView` in Details mode | Explicit columns and row selection; server search/paging/sort are independent of UI virtualization. |
| Document lines | `KryptonDataGridView` with application cell editors | Inline product/UOM lookup is mandatory for the selected editing approach. It is not qualified by a plain text or ComboBox sample alone. |
| Feature/document page | `KryptonPage` containing a UserControl | Stable page identity and disposal owned by the Workbench. |
| Central tab/workspace area | Qualified Workspace/Navigator composition | Follow one shared composition; do not add duplicate tab containers around every page. |
| Dock/pin/auto-hide/float auxiliary panels | `KryptonDockingManager` with the appropriate dockable workspace | Start from a qualified standard pattern and a usable default layout. |
| Global/contextual actions | Krypton Ribbon and qualified menu/button surfaces | Route through the same active-view commands rather than duplicating business handlers. |

Names above are design candidates grounded in inspected Krypton source and examples. Their use must be checked against `110.26.11.334` before the first implementation is called qualified. A newly discovered difference is a recorded finding, not permission for a silent downgrade of the UX.

## Baseline exceptions

| Exception ID | Allowed use | Reason and obligation |
| --- | --- | --- |
| UI-EXC-UC | WinForms UserControl as the application view base | The inspected Standard source has no KryptonUserControl. Put visible content on Krypton containers and apply the shared Dpi/font convention. |
| UI-EXC-TLP | Native TableLayoutPanel for a transparent input layout over a Krypton surface | Inspected KryptonTableLayoutPanel explicitly rejects `BackColor = Color.Transparent` and directs consumers to native TableLayoutPanel for that case. Keep controls themed and verify background rendering, scroll and DPI. |

These are pre-described engineering exceptions within the Owner's fallback rule, not separate runtime acceptance. Other native visual substitutions add a short entry: requirement, preferred control considered, concrete limitation, chosen alternative, affected theme/DPI/keyboard checks and evidence reference. Routine use of a listed exception does not require another Owner approval.

## Read-only lists

Use TreeView for real hierarchy and ListView Details for flat records. A product list with independent columns does not become hierarchical simply to fit a preferred type. Keep record identity separate from row index, local display order and node position.

List filtering and paging must preserve backend authorization/scope. Do not load an unbounded catalog into the UI merely because a control exposes VirtualMode. Older generic KryptonListView documentation and current source differ on virtual API exposure; qualify the exact pinned package and choose server paging first when it fits the use case. If a future read-only screen cannot meet its needed comparison/filter behavior with these defaults, document the specific gap before choosing a grid.

## Inline lookup editors

An application lookup editor can combine approved Krypton controls and a popup list. It must keep the active cell's value, the displayed label and the selected entity ID consistent. Search uses authorized API responses and discards stale responses. Commit requires a selected valid identity; cancel restores the prior committed cell value.

Keep row identity stable while sorting, adding or deleting lines. A lookup response must not write into the row currently occupying the old row index. The editor supports the keyboard and focus contract in [Workbench patterns](WORKBENCH_PATTERNS.md).

Do not build a custom-rendered whole grid or patch Krypton internals as the first approach. If the pinned grid cannot meet inline lookup behavior with a small supported extension, record the failing case and implementation alternatives for a scoped decision before multiplying the pattern across business screens.

## Review and future guardrails

Feature review checks actual constructed controls, Designer output, shared styles and exception references. A future lightweight guard may flag native `Form`, `Panel`, `TextBox`, `Button`, `TreeView`, `ListView` or `DataGridView` creation in feature UI code; it must allow infrastructure, tests and documented exceptions. A source scan is a review aid, not a proof of correct theming or runtime behavior.

Review palette/font overrides, mixed AutoScaleMode assignments, manually multiplied DPI sizes, hidden business payloads in layout persistence, and discarded editor state on failures. Use the affected [acceptance cases](../acceptance/ACCEPTANCE.md); do not rerun unrelated backend business suites solely because a visual default changed.
