# UI design system

The [WF-01 catalogue](WF-01-CATALOGUE.md) implements representative examples. See [WF-01 evidence](../acceptance/evidence/WF-01.md) for platform and qualification limits.

Read [Owner decisions](../decisions/OWNER_DECISIONS.md), [control policy](UI_CONTROL_POLICY.md), [Workbench patterns](WORKBENCH_PATTERNS.md) and [Krypton reference provenance](../references/KRYPTON_REFERENCES.md). Requirements BASE-03 through BASE-07 and OWN-WF-02/04 apply throughout.

## Design objective

Provide a compact desktop workspace for sustained warehouse data entry: readable Vietnamese text, predictable keyboard movement, clear document state and visible errors without losing entered values. Native backend permissions and state transitions determine available actions. The UI displays those decisions and refreshes them through the session/API services.

The design units are a thin application form, feature UserControls, standard field layouts, read-only lists, a document-line editor and shared command/validation presenters. Do not create a new generic UI framework before a feature needs it. Future examples and classes named here are **planned implementation artifacts**, not existing library APIs.

## Typography and spacing

| Token | Initial engineering default | Rule |
| --- | --- | --- |
| Body font | Segoe UI, 10.5pt, regular | Equivalent to 14 logical pixels at 96 DPI: `14 * 72 / 96 = 10.5`. Never interpret the Owner's 14px requirement as 14pt. |
| Emphasis | Body size, bold | Use for important labels and totals; do not create local font families per screen. |
| Section heading | Shared named heading style | Choose and record its size in the qualified showcase; avoid unrelated overrides in feature Designers. |
| Small spacing | 4 logical units | Related controls and compact gaps. |
| Standard spacing | 8 logical units | Field/group separation. |
| Section spacing | 12 or 16 logical units | Separation between independent input sections. |
| Input height | Control preferred height with sufficient padding | Let the font and current DPI determine the required height; do not force every input to a fixed physical-pixel height. |

Spacing and heading choices are engineering defaults and can be refined through the showcase. Record changes and verify affected layouts. Body text must remain at the Owner's default scale unless an intentional named style applies.

Apply the default font through the shared Krypton theme/font mechanism and the application view defaults for native fallback controls. Setting only the top-level Form.Font is not a qualification of all Krypton rendering paths. Check menus, Ribbon, tabs, popup editors, headers, list rows, grid editors and error messages.

## Theme ownership

One application-level theme service owns the Krypton manager and the selected palette. Feature views consume it; they do not create competing global theme managers. The inspected source exposes instance properties for global palette selection and base font, but the implementation must compile against the exact pinned package before treating an example as authoritative.

Qualify a light and a dark built-in palette available in the approved package set. Record the actual palette identifiers in WF-01. Do not import an additional theme/utility package merely because a current online demo uses it. Default palette selection is an engineering choice; additional theme families and automatic OS-theme tracking are not prerequisites for the first purchasing flow.

Define shared semantic styles for ordinary content, read-only data, disabled actions, validation errors, warnings, selected rows, keyboard focus and document status. Feature code refers to these meanings rather than hard-coded RGB values. Error and status messages include text or an icon; color alone must not carry the meaning.

For every used palette, check normal, focused, selected, selected-without-focus, disabled, read-only and invalid states. Native fallback controls require an explicit theme adapter or a documented rendering limitation. Do not mark a theme as qualified based only on the shell's background color.

## DPI and Designer convention

- The executable targets `net48`, with .NET Framework high-DPI opt-in configured at application level. Use the Framework app.config/manifest compatibility pattern and initialize visual styles before constructing controls.
- All application Forms and UserControls use `AutoScaleMode.Dpi`; establish one 96-DPI design convention and review generated Designer changes for accidental scaling-mode changes.
- Do not copy `ApplicationConfiguration.Initialize` or `Application.SetHighDpiMode` bootstrap examples from modern .NET into the `net48` application.
- Do not multiply fonts, child bounds or margins repeatedly during DPI events when framework/control scaling already owns them. DPI-specific image handling must use the current monitor DPI and be repeatable when moving back and forth.
- Maintain a thin `AppForm` based on `KryptonForm` and a thin project-owned `AppUserControl` based on WinForms UserControl. Place feature content on themed containers. No `KryptonUserControl` type is assumed to exist.
- Keep visual inheritance shallow. Complex TableLayoutPanel trees should live in the concrete feature view or a composed layout component, rather than a base form whose inherited layout cannot be edited conveniently in Designer.

Microsoft documents Framework high-DPI opt-in and warns about conflicting manifest settings: [High DPI support](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/high-dpi-support-in-windows-forms). Its TableLayoutPanel guidance also describes nesting and Designer visual-inheritance limitations: [TableLayoutPanel practices](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/controls/best-practices-for-the-tablelayoutpanel-control).

## Designer resource ownership

Keep runtime messages owned by the application in standalone embedded resources. Keep Form/UserControl `.resx` files for property/resource data managed by Windows Forms Designer. The approved [WF-DESIGN-01 design](../superpowers/specs/2026-12-11-wf-design-01-designer-resources.md) plans migration of the ten runtime messages currently in WorkbenchForm.resx; the known Save failure is still unresolved until the [laptop procedure](../acceptance/WF-DESIGN-01-LAPTOP.md) has passing evidence.

Runtime resource access for early startup must remain independent of Form types, Krypton, DI, configuration loading and HTTP. Preserve default Vietnamese values, format placeholders and UI-culture fallback, and verify the emitted assembly resource name. Actual required-message assertions must detect missing/empty values rather than accepting a fallback.

Edit Designer-owned resources through the intended Designer. Review generated property/collection names by their rendered semantics, while requiring application-owned resource data to remain unchanged during Save. Preserve centralized font/DPI ownership, accessibility text, collection order and binding/disposal behavior. Use explicit metadata for the affected representative Form and qualify two real dirty Save/reopen cycles, followed by build/runtime checks of that source. Automatic key-restoration hooks or a successful headless build do not establish this contract.

## Ribbon and Navigation icons — approved WF-ICON-01

The Owner selected Microsoft Fluent UI System Icons **Regular**, with small icons beside existing text and theme-aware PNGs embedded in the application. The [WF-ICON-01 specification](../superpowers/specs/2026-12-11-wf-icon-01-ribbon-navigation.md), [implementation plan](../superpowers/plans/2026-12-11-wf-icon-01-ribbon-navigation.md) and [icon map](WF-ICON-01-ICON-MAP.md) describe the implemented scope. The [closeout](../acceptance/evidence/WF-ICON-01.md#closeout--2026-12-12-asiabangkok) records PR #17 merged and Owner-accepted in the bounded Windows 11 / 96-DPI scope, F17-01 CLOSED and remaining qualification.

Keep the current Medium Ribbon and 16-pixel logical icon convention. Microsoft365Blue uses dark ink and SparkleBlue uses light ink on the Ribbon. The Navigation canvas uses dark ink in both palettes. Render the chosen native16 artwork to 16/20/24/32 physical pixels for the recorded 100/125/150/200% trials, using the actual control's DPI without applying layout scaling twice. Native20 artwork is an explicit alternative optical design, not an automatic replacement for a 16-logical-pixel icon on a 125% monitor. For other DPI values, use the icon specification's deterministic physical-slot/source-size rule and bounded owner-scoped derived images; do not grow the shared cache for every observed DPI or apply sizing twice. Trial 8–12 representative icons on the actual pinned controls before completing the full set.

Use the same semantic icon identity for an operation across surfaces. Retain captions, tooltips, keyboard access and accessible names; do not use translated text as the lookup key. Regular with existing selection highlighting is the baseline. A selected foreground variant may be needed for contrast; it keeps the same shape/meaning. Krypton's disabled treatment remains renderer-owned and is checked on both palettes. Any optional Filled use needs an available matching asset and recorded visual reason; the approved baseline does not require a complete Filled set. Exclude deprecated Color artwork from this selection.

Store a curated, immutable SVG subset and export manifest under the application's Resources/Icons directory; produce committed transparent PNGs through an explicitly pinned development tool. Embed them as neutral raw resources outside Designer .resx and language satellites. Normal builds consume those committed outputs. Keep one explicit image-cache owner, and make Navigation own/dispose its ImageLists and any private copies. Update images in place without recreating editors. Image-only refresh preserves selected/expanded navigation state; existing explicit theme and Reset Layout behavior remains authoritative, including ApplyTheme's current ExpandAll. A missing icon may retain its text label at runtime, but release coverage/resource checks must fail; an unrelated fallback pictogram cannot hide an incomplete mapping.

Read the [laptop procedure](../acceptance/WF-ICON-01-LAPTOP.md) for minimum-window, selected/disabled, palette/DPI, dock/float and packaged-source-independent observations. Existing Designer and L10N evidence retain their own scope; English captions are visually qualified only when actually implemented.

## Input layout pattern

Use a themed content surface containing a scroll host and a TableLayoutPanel-derived input layout. Prefer `KryptonTableLayoutPanel` when its background behavior fits. Native TableLayoutPanel is an allowed, documented exception for a transparent layout over a themed surface; see [control policy](UI_CONTROL_POLICY.md).

The standard vertical form arrangement is:

| Region | Layout responsibility |
| --- | --- |
| Caption/status | Compact shared heading, record/document identity and current state. |
| Input scroll host | Fills the available input region and provides scrolling when content exceeds it. |
| Input table | Auto-sized rows, labels sized for localized text, editor columns that grow with available width. A top-docked auto-sized table is an initial pattern to qualify. |
| Validation summary | Visible text with links/focus to invalid fields; wraps rather than overlapping the next field. |
| Action region | Save/cancel or contextual commands remain reachable without scrolling through all input fields. |

Do not create a separate scroll container for every small group. Avoid deeply nested tables, fixed label widths sized only for English, and absolute row heights that clip wrapped errors. A document grid occupies its allocated content region; the requirement to use TableLayoutPanel for field layout does not mean rendering each grid row as a table of controls.

At a narrow window size, reduce optional whitespace and allow the intended scroll behavior. Do not shrink the body font, hide required fields, or place the Save action outside the reachable client area. Record a practical minimum window size from the qualified showcase instead of claiming arbitrary responsiveness.

## Client UI language — WF-L10N-01

The approved [WF-L10N-01 specification](../superpowers/specs/2026-12-11-wf-l10n-01-client-languages.md) extends the initial Vietnamese UI to `Tiếng Việt` (`vi-VN`) and `English` (`en-US`). From the Ribbon, open **Tùy chọn → Ngôn ngữ giao diện** or **Preferences → UI language**. The command is available before sign-in. Backend Language/Translation administration keeps its own settings.

Show both the active language and the saved language for the next start. Saving the preference changes only the allowed per-user token; keep the running UI language fixed and show an explicit next-start confirmation. A failed save must not report success or change the recorded pending value. Use the normal exit flow later; this first version adds no restart button and never recreates open editors to translate them. Each new process initializes UI culture before the first resource/control/DI consumption through a bounded BCL-only startup path.

Neutral resources remain Vietnamese; `.en-US.resx` supplies genuine English for all delivered client-owned captions, commands, validation, status and startup messages. Preserve Designer ownership of Form properties. Required-key/placeholder tests inspect the English resource set without neutral fallback, and deployed checks must find the English satellite. Localized text includes meaningful accessibility names and format guidance; data values and backend-owned report content retain their source contract.

UI language controls text lookup through `CurrentUICulture`; it does not select regional number/date formats or change `CurrentCulture`, explicit editor culture rules or invariant API data. For example, English guidance must still explain the existing comma-decimal and `dd/MM/yyyy` input conventions where those editors require them. Check longer text in both languages at the existing minimum sizes, palettes and recorded DPI; keep the central 10.5pt font and reachable actions. [L10N acceptance and evidence](../acceptance/evidence/WF-L10N-01.md).

## Text, validation and focus

User-facing business text starts in Vietnamese and uses localization resources; the approved WF-L10N-01 follow-up above adds English within its declared delivered-client scope. Code identifiers remain English. Provide meaningful captions and accessible names for icon-only actions. The permission/state reason for a disabled business command should be available where it helps the user act.

Validation has a field message and, when several fields are invalid, a concise summary. A failed save preserves values, selection and the relevant error. Focus the first actionable invalid field without moving the user into an unrelated tab. Server messages are mapped to safe user-facing errors; raw stack traces and complete request/response payloads are not UI content or log diagnostics.

Loading indicators are local to the affected list/editor. One saving document must not freeze unrelated open documents. Ignore a stale read/lookup result if selection, input text, account context or view lifetime has changed.

## Qualification and evidence

[Acceptance](../acceptance/ACCEPTANCE.md) owns the assertions and result status. This design maps to:

- **WF-UI-01..05:** Krypton-first exceptions, body font, theme states, DPI and scrollable localized input layouts.
- **WF-UI-06..09:** default docking/layout preferences, appropriate TreeView/ListView usage, tab identity and safe layout restoration.
- **WF-UI-10:** repeated tab lifetimes and resource disposal.
- **WF-EDIT-01..10:** master/detail isolation, close guards, document-line editing, keyboard behavior, validation and asynchronous result ownership.

Collect native Windows evidence at 100%, 125%, 150% and 200% for representative surfaces. Record exact OS build, monitor scale, package versions and tested SHA. Mixed-monitor movement, IME and other unavailable device scenarios retain their stated verification limits; they are not inferred from screenshots or Linux builds. Package metadata compatibility, build success, Designer success and interactive UI results remain separate claims.

The WF-01 showcase should exercise a master/detail page, a document header with editable lines, a long scrollable form, lookup popup, error state and docked/auto-hidden/floating auxiliary panel. These examples become the starting point for later feature work after qualification.
