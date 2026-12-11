# Client architecture

Status: target architecture for the recorded [Owner decisions](../decisions/OWNER_DECISIONS.md). WF-00 implements the host and focused test project only; additional production libraries remain planned until a real responsibility requires separation. [Foundation evidence](../acceptance/evidence/WF-00.md).

## Project layout and dependencies

Proposed solution: `MyWHMS.WinForms.sln`, chosen for the stated Visual Studio workflow. The target of the executable remains `net48`; independent libraries can use `netstandard2.0` where that keeps the dependency surface portable and compatible.

| Future project | Target | Responsibility | Allowed first-party references |
| --- | --- | --- | --- |
| `src/MyWHMS.WinForms` | net48, x64 | Composition root, shell, views, command/binding adapters and UI dispatcher | Application, Api, Infrastructure |
| `src/MyWHMS.Client.Application` | netstandard2.0 | ViewModels, use cases, input models, validators and ports | No WinForms, API or Infrastructure implementation dependency |
| `src/MyWHMS.Client.Api` | netstandard2.0 | HTTP, native session, wire DTOs and port implementations | Application |
| `src/MyWHMS.Client.Infrastructure` | net48 | Per-user settings/layout, redacted logging, Excel and Onova adapters | Application; avoid API dependency unless a documented integration actually requires it |
| `samples/MyWHMS.WinForms.Showcase` | net48, x64 | Executable approved UI patterns and qualification surfaces | Shared UI/Application components as introduced in WF-01 |
| `tests/MyWHMS.Client.Tests` | net48 | Logic, binding-boundary, transport-fixture and packaging checks | Only components exercised by the selected test suite |

WF-01 embeds the [sample catalogue](../ui/WF-01-CATALOGUE.md) in the host using separate Bootstrap, ViewModels and Views folders. No separate showcase executable or additional project is needed for these local pages. The host and test paths exist after WF-00. Other names/paths above remain implementation-plan targets. Do not create empty abstraction projects solely to match a diagram. Split reusable UI into a dedicated project only when the host/showcase require that reuse and the resulting reference boundary is useful.

The host references concrete adapters only at composition. Application code consumes interfaces. The API layer maps wire strings, envelopes and endpoint-specific errors to application models without leaking `HttpResponseMessage` or Serenity Row implementation types into views. The Windows infrastructure layer implements ports without becoming a second business database.

## Responsibilities of the selected libraries

| Library | Use | Boundary |
| --- | --- | --- |
| Krypton Suite | Native themed views, layout, pages, workbench and grid | Views own controls; ViewModels do not reference controls. |
| CommunityToolkit.Mvvm | Observable properties and cancellable asynchronous commands | WinForms requires explicit binding/command adaptation; no WPF binding assumptions. |
| FluentValidation 11.x | Input validation and validation results | Do not duplicate the same rules in DataAnnotations/ObservableValidator. Server remains authoritative. |
| MediatR 12.5.0 | Application use-case dispatch and selected pipeline behaviors | Not a network protocol; no need to route every UI property/focus event through it. |
| Microsoft.Extensions.DependencyInjection | Composition and disposal | Explicit scopes for document editors; no global service locator in business views. |
| Microsoft.Extensions.Configuration | Nonsecret configuration | Separate deployment defaults from user preferences; endpoints/settings do not contain passwords/cookies. |
| Serilog | Bounded, redacted operational diagnostics | No full business payloads or auth material in logs. |
| MiniExcel | Spreadsheet adapter | Import validates/previews then invokes authorized server use cases; export respects the feature's server authorization contract. |
| Onova | Release download/preparation/application adapter | Workbench coordinates shutdown; trust and recovery requirements remain application responsibilities. |
| xunit.v3 | Meaningful behavior and contract tests | Qualify the selected runner with net48/VS/CI; UI needs Windows thread/message-loop evidence. |

Foundation configuration precedence is compiled safe defaults, packaged `appsettings.json`, then per-user `client.settings.json`; later sources override earlier ones. No implicit environment/command-line provider is included. Missing server configuration permits an unconfigured startup, while malformed supplied configuration produces a field-specific error without dumping values. WF-00 qualifies this behavior and bounded redacted logging outside binaries; WF-02 adds the real connection/login surface. Initial log engineering defaults are 5 MiB rolling files and at most 10 retained files, with bounded events and measured sink behavior. See the [WF-00 plan](../superpowers/plans/2026-12-10-wf-00-foundation.md).

## Service seams

The following are semantic responsibilities for later interfaces, not invented backend endpoints:

- Session service: native sign-in, active-account identity, passive status/authorization refresh and sign-out; invalidate context across all tabs.
- Typed feature clients: explicit operations supported by the inspected server, such as purchase-order retrieve/save/confirm/close and receipt command inspection.
- Document workspace: stable tab identity, active document, open/focus/close-all coordination and editor scope disposal.
- Editor close guard: one policy used by tab close, shell exit, logout/server change and update. User cancellation stops navigation; uncertain dispatch cannot be treated as an unsent edit.
- UI dispatcher: marshal observable collection/property changes onto the UI synchronization context. Do not use modern-only `Control.InvokeAsync` or block UI with `.Result`/`.Wait()`.
- Lookup service: authorized server querying plus bounded live-session cache; preserve stable IDs and cancel superseded searches.
- Layout/settings services: persist nonbusiness preferences only; ignore/reset incompatible geometry safely.
- Spreadsheet/update services: allow focused tests without running Excel or mutating the real installation.

## State and ownership

| State | Lifetime/storage | Owner |
| --- | --- | --- |
| Current server profile and account binding | Active session; profile configuration may persist without auth material | Session coordinator |
| Authentication cookies/CSRF token | Memory only in the session's CookieContainer | HTTP/session adapter |
| Loaded authorized reference choices | Bounded memory, invalidated on account/scope changes | Lookup/session services |
| Unsaved header/line edits, validation, original source revision | Memory until saved, discarded or process ends | Editor scope |
| In-flight/uncertain command original tuple | Memory during the live process; never an implicit durable queue | Owning editor/use-case scope |
| Dock geometry, window size, column preference, theme selection | Per Windows user, versioned nonbusiness configuration | Layout/settings services |
| UI language (approved WF-L10N-01; planned) | Allowed vi-VN/en-US preference per Windows user; active culture fixed per process | BCL-only preference/startup seam; local language dialog |
| Diagnostics | Per Windows user, bounded files without secrets/business payloads | Logging service |
| Committed document, revision, operation and stock facts | Backend only | MyWHMS |

An editor key is `(ServerProfileId, AccountId, DocumentType, DocumentId-or-DraftId)`. This backend is single-company/multi-warehouse; no fictitious tenant abstraction is required. Each saved document has one editable tab per active context. Multiple unsaved documents receive independent in-memory draft IDs. Replace a temporary identity after successful create without opening a duplicate tab.

## Approved client-language extension

[WF-L10N-01](../superpowers/specs/2026-12-11-wf-l10n-01-client-languages.md) is an approved, still-planned extension after WF-DESIGN-01. It keeps one bounded UI-language token at `%LOCALAPPDATA%\MyWHMS.WinForms\ui-language.txt`, independent of server configuration and strict layout JSON. Custom installations can retain WF-06's separate server/layout directories; this preference follows the Windows account across those installations. Resolve an absolute user-data path before reading; an unavailable path or invalid preference falls back safely to `vi-VN` without reading the working directory or preventing startup.

A BCL-only early seam selects the allowed UI culture once before argument error messages or optional UI dependencies can initialize. It sets only `CurrentUICulture` and `DefaultThreadCurrentUICulture`; existing number/date formatting and wire contracts remain intact. Pass the resulting active/pending language state into composition; do not let resource-consuming constructors run first. Local tests inject temporary preference directories. The shell exposes the language dialog even while logged out; a successful atomic preference save affects the next process, while this process's resource language and live editor objects remain fixed.

The [implementation plan](../superpowers/plans/2026-12-11-wf-l10n-01-client-languages.md) defines exact future files and tests. No backend culture endpoint, new configuration framework, live retranslation service, editor serialization or automatic restart is required. The per-user preference is nonbusiness state under OWN-WF-03, not an extension of the draft-persistence boundary.

## Approved icon-resource extension

[WF-ICON-01](../superpowers/specs/2026-12-11-wf-icon-01-ribbon-navigation.md) introduces a small UI-only catalogue for the approved Fluent Regular pictograms. Stable command/route identifiers map to semantic IconIds, while resource-based labels and existing authorization/routing remain unchanged. A shared catalogue owns decoded bitmaps; Ribbon controls borrow them, and Navigation separately owns its ImageList lifecycle. Palette/DPI changes replace image references without reconstructing live editors or changing document/session state.

The [plan](../superpowers/plans/2026-12-11-wf-icon-01-ribbon-navigation.md) places curated SVG provenance, the export manifest and generated PNGs under `src/MyWHMS.WinForms/Resources/Icons`, with the development-only export script under `scripts/icons`. Existing build-input capture covers those roots. PNGs are explicitly embedded with stable names and `WithCulture=false`; the normal build requires no SVG renderer or network. UI image decoding stays outside Program's BCL-only early diagnostic path. Images do not live in Form Designer resources or language satellites, and have no backend persistence or per-user configuration.

Implementation is PLANNED. Qualification records actual rendered controls, image ownership and exact resources in the staged executable; a successful dependency probe alone does not prove icon rendering. [Icon map](../ui/WF-ICON-01-ICON-MAP.md) · [Evidence](../acceptance/evidence/WF-ICON-01.md).

## Async and interaction rules

Use cancellation for superseded loads and closed views; also check a generation/context token before applying late responses. A cancelled HTTP wait does not prove a mutation rolled back. Disable duplicate submission while a command is running; surface uncertainty separately from validation failures. Keep an editor's working copy stable through transport/session errors.

WinForms-bound lists use a supported binding adapter, such as BindingSource with BindingList-based change notifications, rather than assuming ObservableCollection has identical semantics. Preserve stable line IDs while sorting/filtering. A failed field validation leaves the user's text available for correction; display precision must not silently round the persisted decimal value.

Ribbon commands, shortcuts and page actions resolve against the active page. They share `CanExecute`, busy, permission and close-guard state. Avoid independent button implementations that bypass these guards. Event handlers adapt UI events and report exceptions; business workflows are separately testable.

Views must dispose bindings, subscriptions, CTS objects and their DI scope. Framework/design-time construction must not make network calls, access production credentials, run migrations or require a signed-in user.

## Backend boundary

The desktop never opens SQL connections to the business database. Authorization, warehouse restrictions, numbers, precision/rounding policy, inventory costing, reservations and state transitions execute in MyWHMS. Display estimates are labelled as such until authoritative results arrive. Re-read server results after successful mutations; do not infer a committed state from HTTP dispatch alone.

No first-party JWT/OpenAPI/C# SDK is assumed. The typed adapter records tested source compatibility and endpoint fixtures. When backend source changes, inspect the contract delta; a client version string cannot substitute for a real compatibility check. See [Backend integration](BACKEND_INTEGRATION.md) and [source provenance](../references/SOURCE_PROVENANCE.md).

## Extensions deliberately bounded

- No generic metadata-driven form engine, plugin framework or automatic service generator is required for the first flow.
- No offline SQL mirror, durable draft database or replay worker is included.
- Do not implement server stock/business algorithms in MediatR handlers in the desktop.
- Reuse server-authorized file/report outputs where available. Select an embedded preview/printing component only if a concrete client workflow needs it; do not introduce WebView2 or a PDF renderer as an unexamined baseline dependency.
- Exact package/toolchain, test runner, resource loading and Designer compatibility are WF-00 deliverables. [Dependency policy](../engineering/DEPENDENCIES.md).

## Acceptance and change impact

Core dependency, shared binding, font/palette, session, DTO serialization and close-guard changes can affect many screens. Their impact plans must include downstream paths; narrow feature edits may reuse justified unaffected evidence. Every receipt retains its original tested SHA. [Acceptance](../acceptance/ACCEPTANCE.md) · [testing policy](../engineering/TESTING_CI_POLICY.md).
