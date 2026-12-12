# Acceptance contract

Baseline date: 2026-12-10. The tables retain initial statuses. [WF-01 evidence](evidence/WF-01.md) records the workbench subset and its limits. [WF-00 evidence](evidence/WF-00.md) records the actual foundation case dispositions and tested revisions. WF-00 is merged and **OWNER_ACCEPTED / CLOSED (delivered scope)**; target Windows 10/11 interactive, Designer and DPI qualification remain NOT_VERIFIED. G-FOUNDATION remains OPEN. Owner acceptance does not change a NOT_VERIFIED case to PASS. The open items must be qualified before G-FOUNDATION can pass. WF-01 is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**; [WF-01 closeout](evidence/WF-01.md#closeout--2026-12-10-asiabangkok) records final PR and main CI, both findings closed and the actual tested identities. G-WORKBENCH, G-EDITOR and G-RECOVERY remain OPEN; target desktop/DPI/IME/Designer/configuration cases remain NOT_VERIFIED where outstanding. WF-01A is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)** with **RETAIN_NATIVE**; [WF-01A closeout](evidence/WF-01A.md#closeout--2026-12-11-asiabangkok) records the retained WF-BIND-01..10 scope, review findings closed, final PR/main CI and original evidence identities. The [WF-01A spec](../superpowers/specs/2026-12-10-wf-01a-kgysoft-binding.md#5-acceptance-matrix) defines the binding cases. Historical A/B evidence retains its original limits, and the local binding trial does not close any whole-product gate. WF-02 is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**. [WF-02 closeout](evidence/WF-02.md#closeout--2026-12-11-asiabangkok) records native cookie/CSRF session and typed read/export/download coverage, F5-01 closure, exact PR/main CI and the original local/backend pairing. G-API and G-RECOVERY remain OPEN: live idle-ticket sliding, live role/grant revocation, later write/upload/print and integrated editor recovery, and outstanding target desktop/Designer checks retain their separate qualifications. WF-03 is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**. [WF-03 closeout](evidence/WF-03.md#closeout--2026-12-11-asiabangkok) records the purchasing master-data subset of WF-BIZ-01 and applicable WF-EDIT/WF-UI/WF-API/WF-REC cases, F6-01/F6-02 closure, exact PR/main CI and local/backend pairing. Master-data Create/Update and read-only reconciliation are qualified only within the recorded scope; purchase document actions, full recovery and target interactive/Designer/DPI remain separate. G-EDITOR, G-API, G-RECOVERY and G-PURCHASE-FLOW remain OPEN. WF-04A and WF-04B are **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**. [WF-04 closeout](evidence/WF-04.md#closeout--2026-12-11-asiabangkok) records F7-01..04 closure, exact PR/main and local/backend evidence for the purchase-order/receipt, scoped inquiry and command-recovery subset of WF-BIZ-02..07 and applicable WF-UI/WF-EDIT/WF-API/WF-REC cases. WF-05 is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**. [WF-05 closeout](evidence/WF-05.md#closeout--2026-12-11-asiabangkok) records F8-01/F8-02 closure, integrated automated Windows 11 Workbench and native HTTP qualification, live authorization revocation, exact Post replay, purchase-to-stock reconciliation, the named receipt-cancel/dependency rejections and exact tested identities. Remaining platform and business matrix cases retain their individual dispositions. The historical WF-05 Designer save-preservation result is FAIL; the separately accepted WF-DESIGN-01 closeout below records its bounded remediation. G-FOUNDATION, G-WORKBENCH, G-EDITOR, G-API, G-RECOVERY and G-PURCHASE-FLOW remain OPEN. WF-07 is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**. [WF-07 closeout](evidence/WF-07.md#closeout--2026-12-11-asiabangkok) records F9-01–03 closure, customer master maintenance and filtered Excel, SalesOrder reservation/fulfillment, SalesDelivery and exact operation recovery, the bounded WF-07-01..04 and affected WF-BIZ/WF-UI/WF-EDIT/WF-API/WF-REC checks, and exact PR/main/local/backend evidence identities. WF-08 is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**. [WF-08 closeout](evidence/WF-08.md#closeout--2026-12-11-asiabangkok) records F10-01–03 closure, the bounded transfer, count, adjustment and commercial-return workflows and affected WF-BIZ-06/07/09, WF-API, WF-EDIT, WF-REC, WF-BASE and WF-UI checks, with exact PR/main and original local/backend evidence identities. WF-09 is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**. [WF-09 closeout](evidence/WF-09.md#closeout--2026-12-11-asiabangkok) records F11-01–03 closure, the bounded reporting/dashboard, authorized Excel/native tabular print, settings, administration, attachments, personal profile and Todo workflows and affected WF-BIZ-01/10, WF-API-04/05/06/09, WF-REC, WF-UI and WF-BASE checks, with exact PR/main and original local/backend evidence identities. WF-06 is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**. [WF-06 closeout](evidence/WF-06.md#closeout--2026-12-11-asiabangkok) records F12-01–03 closure, the bounded Windows 11 ordinary-user local-file install/update/restart/recovery subset of WF-UPD-01..08 and affected WF-BASE/WF-EDIT/WF-REC/WF-UI cases, and exact PR/main and original local evidence identities. G-DISTRIBUTION remains OPEN for Windows 10, hosted HTTPS and remaining platform/recovery qualification. G-COVERAGE remains OPEN; these decisions do not change any whole-product gate or outstanding case to PASS. The tables below retain baseline initial statuses; consult each increment's evidence for actual bounded dispositions.

Read [Owner decisions](../decisions/OWNER_DECISIONS.md), [roadmap](../roadmap/ROADMAP.md) and [testing policy](../engineering/TESTING_CI_POLICY.md). Case IDs identify observable requirements; they do not prescribe one test per row or require every case to run for every increment.

## Gates and ownership

| Gate | Owning increments | Cases | Completion evidence |
| --- | --- | --- | --- |
| G-FOUNDATION | WF-00; WF-DESIGN-01 for the Designer/resource subset | WF-BASE-*; DES-01..08 subset | Exact toolchain/dependencies, Windows build, Designer/MVVM, configuration/logging, test-runner and packaged-launch evidence |
| G-WORKBENCH | WF-01; WF-L10N-01 language subset; WF-ICON-01 icon subset | WF-UI-*; L10N-01..08 and ICON-01..08 subsets | Actual Windows theme/DPI/layout/navigation observations and focused automated assertions |
| G-EDITOR | WF-01, WF-03, WF-04A/B | WF-EDIT-* | Verified reusable editor first, then real master-data and document bindings |
| G-API | WF-02 and each endpoint adapter increment | WF-API-* | Real HTTP against the declared disposable backend plus typed-contract tests |
| G-RECOVERY | Integrated from WF-01/02; whole-flow qualification in WF-05 | WF-REC-* | Session, transport, uncertainty and RAM-only preservation scenarios |
| G-PURCHASE-FLOW | WF-03, WF-04A, WF-04B, qualified in WF-05 | WF-BIZ-01..08 | Authorized master data -> PO -> receipt -> independently reconciled inventory |
| G-COVERAGE | WF-07..09 | WF-BIZ-09..10 plus feature-specific cases added by those increments | Behavior/permission inventory reconciled to implemented client features |
| G-DISTRIBUTION | WF-06 | WF-UPD-* | Per-user packaged install/update/recovery on qualified Windows x64 targets |

Do not declare a whole gate PASS while an applicable case is FAIL, BLOCKED or NOT_VERIFIED. A bounded early increment can pass its explicitly named subset without closing the whole gate. NOT_APPLICABLE requires a concrete scope reason; it cannot erase an Owner requirement from the roadmap. Owner acceptance, local verification, PR CI and main CI are separate records.

## Foundation

| Case | Observable acceptance | Initial status |
| --- | --- | --- |
| WF-BASE-01 | Application targets `net48`; all five Owner Krypton packages resolve to `110.26.11.334` and MediatR to `12.5.0`; no floating/Canary/Lite substitution. | NOT_VERIFIED |
| WF-BASE-02 | A clean restore/build uses committed exact package resolution. A changed unresolved dependency input is detected by the chosen locked-restore procedure. Record transitive dependencies and binding redirects. | NOT_VERIFIED |
| WF-BASE-03 | Packaged x64 output starts on declared Windows 10/11 builds without relying on source directories, Visual Studio-only DLLs or development credentials. Required Framework prerequisites are documented. | NOT_VERIFIED |
| WF-BASE-04 | Client business operations use the API boundary; no backend `net10.0` web-assembly reference or direct business-database connection is introduced. | NOT_VERIFIED |
| WF-BASE-05 | Qualified Visual Studio/MSBuild opens the representative Krypton form in Designer and builds resources. Chosen MVVM generator syntax compiles with the pinned compiler. | NOT_VERIFIED |
| WF-BASE-06 | The selected xunit.v3 runner discovers and executes the actual `net48` test project on Windows; a deliberate failing fixture is reported as failure and the restored fixture reports success. | NOT_VERIFIED |
| WF-BASE-07 | Configuration precedence is deterministic; invalid server configuration produces an actionable error. Logs redact credentials/cookies/tokens/business bodies and have bounded retention outside binary files. | NOT_VERIFIED |
| WF-BASE-08 | Evidence identifies source revision, exact toolchain/packages, architecture, OS builds and reference provenance. Package metadata or a source review is not labeled runtime verification. | NOT_VERIFIED |

## WF-DESIGN-01 — Designer resource preservation

**MERGED / OWNER_ACCEPTED / CLOSED (delivered scope).** [PR #14](https://github.com/chung6a8m/MyWHMS.WinForms/pull/14), F14-01 CLOSED; verified on the Windows 11 and Visual Studio 2022 environment at 96 DPI. The [closeout](evidence/WF-DESIGN-01.md#closeout--2026-12-11-asiabangkok) records exact PR/main CI and original laptop/dirty-source identities. The historical WF-05 save-preservation FAIL remains visible. [Specification](../superpowers/specs/2026-12-11-wf-design-01-designer-resources.md#6-acceptance-matrix) · [Laptop procedure](WF-DESIGN-01-LAPTOP.md) · [Execution evidence](evidence/WF-DESIGN-01.md)

| Case | Observable acceptance | Result on recorded candidate |
| --- | --- | --- |
| DES-01 | Supported Visual Studio opens WorkbenchForm with committed metadata and representative Krypton controls. | PASS |
| DES-02 | Two dirty edit/Save/close/reopen cycles retain application-owned key/value/placeholder data and persist the intended layout edits. | PASS |
| DES-03 | The post-save assembly resolves all ten original runtime messages, configuration formats and UI-culture/neutral fallback. | PASS |
| DES-04 | Local constructors and the actual preview preserve configured/unconfigured status, captions, accessibility names and collection contents. | PASS |
| DES-05 | Shared font/DPI convention, layout/scrolling, Reset/bindings and disposal survive serialization. | PASS at 96 DPI, with the recorded minimum-size layout |
| DES-06 | The matching stage emits useful localized diagnostic text with correct exits, no modal window and retained incomplete-dependency behavior. | PASS |
| DES-07 | Locked build, affected tests and configured PR CI pass on their recorded inputs; interactive Designer is separately proved. | PASS |
| DES-08 | Evidence distinguishes actual tested SHA, dirty trial patch/digest, IDE observations, build/package identities and PR CI. | PASS |

These cases own the Designer portion of WF-BASE-05 and affected WF-BASE-03/07 and WF-UI-02/04/05/10 subsets. A narrow PASS does not close other G-FOUNDATION cases or qualify an untested Windows/VS/DPI environment. Application resource checks require real nonempty expected messages; an empty-string or key-name fallback is not proof that the resource exists.

## WF-L10N-01 — English/Vietnamese client UI

**MERGED / OWNER_ACCEPTED / CLOSED (bounded runtime scope).** Design approved on 2026-12-11 (Asia/Bangkok); Owner accepted the bounded runtime delivery on 2026-12-12. [PR #15](https://github.com/chung6a8m/MyWHMS.WinForms/pull/15) and [closeout](evidence/WF-L10N-01.md#closeout--2026-12-12-asiabangkok) preserve exact evidence. F15-02 CLOSED; F15-01 OPEN / BLOCKED, deferred by Owner and tracked in [issue #16](https://github.com/chung6a8m/MyWHMS.WinForms/issues/16). The implementation uses the accepted WF-DESIGN-01 resource ownership. The [specification](../superpowers/specs/2026-12-11-wf-l10n-01-client-languages.md), [plan](../superpowers/plans/2026-12-11-wf-l10n-01-client-languages.md), [laptop procedure](WF-L10N-01-LAPTOP.md) and [evidence](evidence/WF-L10N-01.md) define the checks and record open qualification. PR #13 contains the original planning dossier.

| Case | Observable acceptance | Candidate result |
| --- | --- | --- |
| L10N-01 | Language entry and authorization independence: local selector before login, without backend or administration permission. | PASS in staged and hosted scope |
| L10N-02 | Preference lifecycle and fixed session culture: active/saved next-start values, honest save failure, no in-session culture mutation. | PASS in staged and hosted scope |
| L10N-03 | Complete translated resource contract: genuine English text across delivered client-owned UI; exact keys/format placeholders, mnemonics and accessible names; dirty Designer Save/reopen in both `(Default)` and `en-US`; fallback cannot pass completeness. | English Designer save BLOCKED (F15-01, Owner-deferred); compiled and runtime checks executed |
| L10N-04 | Packaged resources and startup diagnostics: hash-verified staged en-US satellite inspected independently of test output, actual resource lookup and both-language useful failure text; existing exits, no-window and incomplete-dependency behavior. | PASS in staged and archive scope |
| L10N-05 | Restart round trip and recovery defaults: VI→EN→VI, per-user persistence/isolation and safe vi-VN default for missing/corrupt/unsupported preferences. | Round trip PASS; second Windows account NOT_VERIFIED |
| L10N-06 | Editor and operation safety: selection does not close/rebuild editors or lose pending input; normal dirty/in-flight/uncertain close guards remain effective. | Dirty editor and in-flight checks executed; language selection during uncertain operation NOT_VERIFIED |
| L10N-07 | Business format and wire invariance: existing numeric/date/ID semantics and invariant requests are preserved under both UI languages. | Bilingual HttpFixture checks executed |
| L10N-08 | Visual/accessibility qualification and evidence: both-language representative layouts/themes/DPI, longer labels and exact execution/package/CI provenance with explicit limits. | Observed Shell/Preview layout checks executed; broader business-surface visual/accessibility/DPI/platform qualification NOT_VERIFIED |

This owns a bounded G-WORKBENCH subset and affects WF-BASE-03/07/08, WF-UI-01..05/09/10, WF-EDIT-02/06, WF-API-07, existing recovery guards and WF-UPD resource/preference persistence. Qualify the actual delta; no whole gate closes merely because the selector works. The `en-US` fallback check in the preceding Designer-only stage becomes an actual-English expectation after WF-L10N-01; continue testing neutral fallback with an unsupported culture separately. The historical Designer FAIL and unrelated open cases remain unchanged.

## WF-ICON-01 — Ribbon and Navigation icons

**MERGED / OWNER_ACCEPTED / CLOSED (bounded Windows 11 / 96-DPI scope).** Option A selected and design approved on 2026-12-11 (Asia/Bangkok); Owner accepted the delivered scope on 2026-12-12. [PR #17](https://github.com/chung6a8m/MyWHMS.WinForms/pull/17), F17-01 CLOSED; [closeout](evidence/WF-ICON-01.md#closeout--2026-12-12-asiabangkok) preserves original execution identities and independent raw archive review. The [spec](../superpowers/specs/2026-12-11-wf-icon-01-ribbon-navigation.md), [plan](../superpowers/plans/2026-12-11-wf-icon-01-ribbon-navigation.md), [map](../ui/WF-ICON-01-ICON-MAP.md), [laptop procedure](WF-ICON-01-LAPTOP.md) and [evidence](evidence/WF-ICON-01.md) define the increment. The evidence separates local, PR CI, main CI and Owner acceptance; Windows 10, actual higher/mixed DPI, wider state/accessibility and sustained renderer lifetime remain NOT_VERIFIED. F15-01 remains separately OPEN / BLOCKED.

| Case | Observable acceptance | Local disposition |
| --- | --- | --- |
| ICON-01 | Complete semantic coverage and stable identity: every current scoped command/root/permitted leaf maps independently of its caption, including special and conditional commands. | PASS |
| ICON-02 | Fluent Regular selection, representative trial and asset provenance: recorded 8–12-icon Windows pilot, complete-set review, pinned source/license/export and reproducible PNGs. | PASS within the recorded trial |
| ICON-03 | Neutral embedded resources and packaged availability: exact expected PNGs decode from the built and actual staged executable; no source/cwd/network or language-satellite dependency. | PASS |
| ICON-04 | Medium Ribbon integration and command preservation: small icons with existing text, disabled state and unchanged handlers/eligibility/keyboard behavior. | PASS in hosted and staged scope |
| ICON-05 | Navigation selection, permission and docking preservation: correct normal/selected images, unchanged authorized nodes/routes, image-only refresh preserves selection/expansion and dock/float mode while explicit theme/reset behavior remains authoritative. | PASS in hosted scope |
| ICON-06 | Theme, DPI and accessibility: clear icons/labels on actual palettes and recorded scales, minimum size and caption length; no font shrinking or double scaling; deterministic sizing and bounded ownership for nonstandard DPI. | 96-DPI scope observed. Higher DPI and mixed-monitor NOT_VERIFIED |
| ICON-07 | Editor state and image lifetime safety: live data/control identities preserved, owned caches/ImageLists replaced/disposed correctly with bounded resource use. | Hosted editor and owner-disposal checks PASS. Wider renderer lifetime NOT_VERIFIED |
| ICON-08 | Focused verification and evidence provenance: candidate/source/asset/build/package/GUI/CI identities and results remain distinct, with explicit reused and unverified scope. | PASS within accepted evidence scope; F17-01 CLOSED; see exact main CI disposition and archive limits in closeout |

These cases cover a bounded G-WORKBENCH subset and affected WF-UI-01..06/10, WF-BASE-02/03/08, editor preservation and package-resource assertions. The existing dependency probe does not render the Shell; staged resource inspection and actual packaged UI observation are separate requirements. English visual results require an implemented L10N candidate. Designer Save is requalified only for a concrete Designer-owned delta; no icon-only result closes the historical Designer FAIL or a whole-product gate.

## Workbench and visual system

The normative behavior is in [Design System](../ui/UI_DESIGN_SYSTEM.md), [control policy](../ui/UI_CONTROL_POLICY.md) and [Workbench patterns](../ui/WORKBENCH_PATTERNS.md).

| Case | Observable acceptance | Initial status |
| --- | --- | --- |
| WF-UI-01 | Representative screens use the Krypton-first control mapping. Every native/custom exception has a concrete reason and shares applicable theme/font behavior. | NOT_VERIFIED |
| WF-UI-02 | Default body font is the configured 14-logical-pixel equivalent (10.5pt at 96 DPI), including relevant native fallbacks; large-DPI rendering does not double-scale the font. | NOT_VERIFIED |
| WF-UI-03 | Qualified light/dark palettes keep text and status readable in normal, selected, unfocused, disabled, error and focus states, including popup editors and native fallbacks. | NOT_VERIFIED |
| WF-UI-04 | Representative Form/UserControl, popup, Ribbon and editor work at 100/125/150/200% on recorded Windows builds. Monitor-transition behavior is separately recorded when tested. | NOT_VERIFIED |
| WF-UI-05 | Long Vietnamese labels, validation messages and long input forms remain usable in the TableLayoutPanel/scroll pattern at the supported minimum window size; primary actions remain reachable. | NOT_VERIFIED |
| WF-UI-06 | Default Workbench is immediately usable; auxiliary panels dock/pin/auto-hide/float as designed. Save/reset of layout affects geometry/preferences only. | NOT_VERIFIED |
| WF-UI-07 | Hierarchical lists use TreeView appropriately; flat read-only records use ListView Details. Search/paging handles bounded data and does not silently load every server record. | NOT_VERIFIED |
| WF-UI-08 | Opening an existing document focuses its existing tab; multiple new drafts and different documents retain independent identities and state. | NOT_VERIFIED |
| WF-UI-09 | Corrupt, incompatible or off-screen layout preferences recover to a visible usable default without restoring unsaved business content or deleting unrelated user files. | NOT_VERIFIED |
| WF-UI-10 | Repeated opening/closing of tabs releases their subscriptions, cancellation scopes and disposable resources; closed views do not receive delayed UI updates. | NOT_VERIFIED |

## Master/detail and document editors

| Case | Observable acceptance | Initial status |
| --- | --- | --- |
| WF-EDIT-01 | Master-data edit state is independent of the displayed list row; unsuccessful or cancelled edits do not appear as saved list data. | NOT_VERIFIED |
| WF-EDIT-02 | Changing selection, closing a dirty tab and normal application exit honor Save / Discard / Cancel. A failed save does not close the editor. | NOT_VERIFIED |
| WF-EDIT-03 | Each document tab owns its header and lines. Editing, validation or saving one document does not mutate another document's UI state. | NOT_VERIFIED |
| WF-EDIT-04 | Product/UOM lookup edits inside the grid cell; choosing a result commits the intended identity, cancelling preserves the prior value, and focus returns to the defined editing position. Receipt-source lines use their authorized parent-line selection contract. | NOT_VERIFIED |
| WF-EDIT-05 | Tab, Shift+Tab, Enter and Esc follow the documented commit/cancel and navigation rules; validation failure and popup closure do not lose focus or silently commit an invalid value. | NOT_VERIFIED |
| WF-EDIT-06 | Quantity/price/date input preserves exact permitted values across display and transport; partial/invalid input is reported without replacing the user's input with a rounded or zero value. | NOT_VERIFIED |
| WF-EDIT-07 | Stable line identity survives insert, remove, sort and refresh; responses/errors apply to the intended line, not its former row index. | NOT_VERIFIED |
| WF-EDIT-08 | A pending save prevents duplicate dispatch and incompatible edits. Late responses cannot update an editor from a different document/account/selection generation. | NOT_VERIFIED |
| WF-EDIT-09 | Server validation and revision conflicts retain the user's unsaved input for resolution; the client does not silently overwrite server changes or discard the local editor. | NOT_VERIFIED |
| WF-EDIT-10 | Successful save establishes the returned authoritative snapshot/revision and clean state. A stale asynchronous selection load cannot replace the newly selected record. | NOT_VERIFIED |

## HTTP, session and authorization

Read [backend integration](../architecture/BACKEND_INTEGRATION.md) for the exact inspected contract. These are defensive tests on a disposable authorized backend, not claims about all Serenity versions.

| Case | Observable acceptance | Initial status |
| --- | --- | --- |
| WF-API-01 | Native login obtains the expected cookie/CSRF context; protected JSON calls use the session adapter. Redirected HTML or an unexpected content type is handled as an error, not as successful JSON. | NOT_VERIFIED |
| WF-API-02 | Session context binds to the expected account and refreshes effective permissions/readable warehouses through the current contract. Account-binding headers never substitute for authenticated identity. | NOT_VERIFIED |
| WF-API-03 | Expired/inactive authentication is recognized; editors survive in memory and mutation dispatch is blocked until appropriate recovery. | NOT_VERIFIED |
| WF-API-04 | A changed-account response isolates old editor content and prevents it from being submitted under the newly active identity. | NOT_VERIFIED |
| WF-API-05 | Antiforgery rejection is distinguished from expiry and business validation. Any token renewal is bounded; a rejected or uncertain mutation is not blindly replayed. | NOT_VERIFIED |
| WF-API-06 | Revoked functional permission or warehouse scope is reflected after recovery and enforced by the server on subsequent operations; cached UI permission does not grant access. | NOT_VERIFIED |
| WF-API-07 | Endpoint-specific integer/decimal/date representations round-trip correctly. Test boundary precision and Vietnamese display culture without changing invariant wire data. | NOT_VERIFIED |
| WF-API-08 | Concurrent tabs share session-refresh coordination. Passive status polling does not silently extend an idle session, and stale refresh responses cannot restore outdated context. | NOT_VERIFIED |
| WF-API-09 | Downloads, uploads, print and report/export requests use their actual authentication, account and authorization contracts; the adapter does not treat them as anonymous URL launches. | NOT_VERIFIED |
| WF-API-10 | Every adopted endpoint/lookup has a source-mapped typed contract. Lookup permission equivalence is proved; a broader-permission List endpoint or evaluated web script is not silently substituted for a native lookup contract. | NOT_VERIFIED |

## Recovery and RAM-only boundary

Read [recovery contract](../engineering/RECOVERY_CONTRACT.md). Tests must distinguish an unsent editor, a confirmed failure and an uncertain dispatched operation.

| Case | Observable acceptance | Initial status |
| --- | --- | --- |
| WF-REC-01 | Transient network failures preserve the current editor and actionable error state in memory; reconnect does not automatically submit it. | NOT_VERIFIED |
| WF-REC-02 | Same-account re-authentication refreshes permission/scope and resumes eligible editor work; revoked scope keeps the affected content locked. | NOT_VERIFIED |
| WF-REC-03 | A dispatched uncertain operation retains its original tuple in the live session. No blanket POST retry, new operation ID or changed input revision is generated automatically. | NOT_VERIFIED |
| WF-REC-04 | Qualified inspection distinguishes Committed / Conflicted / Unknown. Replay occurs only when the original tuple is available and the action's inspected contract permits it. | NOT_VERIFIED |
| WF-REC-05 | An uncertain ordinary save without durable operation identity is reconciled against server state before any further explicit save; no generic exactly-once guarantee is claimed. | NOT_VERIFIED |
| WF-REC-06 | Normal close/update is blocked or cancelled while a mutation is in flight or unresolved. The unsaved-edit Discard choice is not used to erase uncertain-operation state. | NOT_VERIFIED |
| WF-REC-07 | After unexpected process loss, startup does not restore disk drafts or a hidden journal and does not replay prior requests. Opening records re-reads authoritative server state; lost unsaved RAM state is an accepted limitation. | NOT_VERIFIED |
| WF-REC-08 | Server-profile/account switches cannot reuse another context's editor state, request generation or pending command tuple. | NOT_VERIFIED |
| WF-REC-09 | Logs, layout/preferences, updater staging and diagnostics do not serialize unsaved business bodies, credentials or cookies as a covert recovery store. | NOT_VERIFIED |
| WF-REC-10 | Cancellation, timeout or a closed transport is not treated as proof of server rollback after dispatch. The operation remains uncertain until the contract resolves it. | NOT_VERIFIED |

## Business slice and eventual coverage

These are entry requirements. Each increment must add concrete fixture values and the relevant backend lifecycle assertions to its impact/acceptance plan; this table does not replace the domain contract.

| Case | Observable acceptance | Initial status |
| --- | --- | --- |
| WF-BIZ-01 | Authorized warehouse, supplier, product and UOM data needed for purchasing can be selected/maintained through the agreed master-data contract without widening permissions. | NOT_VERIFIED |
| WF-BIZ-02 | PO creation/update round-trips header and stable lines with the actual request contract; create omits existing identity/revision and update uses its saved revision. | NOT_VERIFIED |
| WF-BIZ-03 | PO confirm/cancel/close expose only eligible operations and preserve the backend's lifecycle/reservation/fulfillment rules, including rejection paths. | NOT_VERIFIED |
| WF-BIZ-04 | Receipt lines originate from the selected eligible PO lines. Changing a parent protects dirty lines; arbitrary products or duplicate source-line bindings are not accepted as receipt input. | NOT_VERIFIED |
| WF-BIZ-05 | Receipt posting and inventory inquiry reconcile quantity, UOM/conversion and server-authoritative acquisition amounts; the client does not recompute booked amounts from rounded unit costs. | NOT_VERIFIED |
| WF-BIZ-06 | Receipt reversal follows the existing newest-effective/dependency/scope guards and exact-operation contract. Commercial-return workflows receive their own later-increment coverage. | NOT_VERIFIED |
| WF-BIZ-07 | Read, create, edit and each business transition respect current functional and warehouse authorization, including revoked and out-of-scope fixtures. | NOT_VERIFIED |
| WF-BIZ-08 | The first complete purchase/receipt flow has an independent expected-result fixture and authorized backend inventory/ledger reconciliation; a toast or successful HTTP status alone is insufficient. | NOT_VERIFIED |
| WF-BIZ-09 | The full-function inventory maps every in-scope backend behavior to a client screen/action, acceptance evidence or explicit remaining roadmap increment; planned functions are not counted as implemented. | NOT_VERIFIED |
| WF-BIZ-10 | Report/export/import/print behavior preserves authorized scope, exact numbers, dates, Vietnamese text and identifiers with leading zeros where applicable; fixture files and observed outputs are retained. | NOT_VERIFIED |

## Distribution and updates

Read [distribution/update contract](../engineering/DISTRIBUTION_UPDATE.md) and [WF-06 closeout](evidence/WF-06.md#closeout--2026-12-11-asiabangkok) for actual bounded dispositions. The rows below retain their baseline initial statuses.

| Case | Observable acceptance | Initial status |
| --- | --- | --- |
| WF-UPD-01 | A standard Windows user can run the per-account packaged x64 application from its designated writable directory; user settings/logs/layout remain outside binaries. | NOT_VERIFIED |
| WF-UPD-02 | The qualified update trust/integrity contract accepts the intended release and rejects tampered, wrong-product, wrong-architecture or incompatible packages before replacing live binaries. | NOT_VERIFIED |
| WF-UPD-03 | Applying an update is user initiated. Cancel leaves the app usable; Save failure blocks exit; Discard applies only to unsent edits. | NOT_VERIFIED |
| WF-UPD-04 | In-flight or uncertain mutations prevent updater launch until reconciled; the update path cannot bypass normal editor/session guards. | NOT_VERIFIED |
| WF-UPD-05 | Cancelled/failed download or staging preserves the running version. Concurrent instances cannot start competing replacement operations, and no process is forcibly terminated. | NOT_VERIFIED |
| WF-UPD-06 | Successful update/restart launches the intended version, preserves settings/layout and starts with the RAM-only boundary intact; lost editor state or an old mutation is not silently replayed. | NOT_VERIFIED |
| WF-UPD-07 | An interrupted/failed update can recover the last qualified version using the tested recovery procedure, without blanket deletion of settings, logs or unrelated files. | NOT_VERIFIED |
| WF-UPD-08 | Release evidence records package digest, version, qualified backend pairing, OS/architecture and update/recovery outcomes. Local-file trial evidence is not mislabeled qualification of a hosted release channel. | NOT_VERIFIED |

## Receipt requirements

Every executed or reused result records the case/gate scope, result, evidence level, candidate source SHA, actual tested SHA, backend SHA/version, exact toolchain/package inputs, Windows build/architecture/DPI, commands and arguments with secrets removed, timestamp, test output/artifact location, and limitations. A reused result additionally records its original receipt, the full delta to the candidate and why the assertion is unaffected.

An Owner decision is evidence of intended behavior. Owner acceptance of an increment is a separate explicit event identifying the reviewed candidate and limitations. No acceptance is inferred from this documentation commit or from an unrelated accepted backend run.
