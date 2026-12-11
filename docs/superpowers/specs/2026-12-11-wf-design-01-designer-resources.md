# WF-DESIGN-01 — Designer resource ownership and save preservation

Date: 2026-12-11 (Asia/Bangkok). Design: **OWNER_APPROVED** through the Owner's acceptance of the separate WF-DESIGN-01 proposal and request to commit its documentation. Implementation: **PLANNED**. New acceptance cases DES-01..08: **NOT_VERIFIED**. This documentation records intended behavior; it contains no new product implementation or interactive Designer evidence.

Source baseline: `b5a4226cd01991fd5f2f484ddba7c4b1cb78e601`. Read the [implementation plan](../plans/2026-12-11-wf-design-01-designer-resources.md), [laptop procedure](../../acceptance/WF-DESIGN-01-LAPTOP.md), [evidence record](../../acceptance/evidence/WF-DESIGN-01.md), [testing policy](../../engineering/TESTING_CI_POLICY.md) and [Owner decisions](../../decisions/OWNER_DECISIONS.md).

## 1. Outcome and scope

A developer can open `WorkbenchForm` in the supported Visual Studio Designer, make an ordinary layout edit, save, close and reopen it without losing application messages or changing the established font, DPI, controls and binding behavior.

This increment owns the Designer portion of WF-BASE-05 and its directly affected resource, startup and preview regressions. WF-05 remains closed in its accepted first-flow scope. Its historical Designer failure remains recorded at its original identity.

The implementation changes one representative Form, the application resources it currently owns incorrectly, their two runtime consumers, project metadata and focused tests. It preserves `net48`, Windows x64, current package locks and Krypton `110.26.11.334`.

Backend behavior, cookie/CSRF authentication, business workflows, Onova behavior and persistent state are outside this change. No backend fixture is needed. Do not migrate every screen to Designer, add a localization framework, patch a vendor serializer, upgrade dependencies or change `AppForm` globally without a concrete finding and revised impact analysis.

## 2. Observed problem and current source

The [WF-05 Designer observation](../../acceptance/evidence/WF-05.md#designer-observation) records Visual Studio Community 2022 `17.14.37906.3`. `WorkbenchForm.cs` initially lacked an available design surface. A temporary `Form` subtype enabled opening it. Saving generated broad source/resource changes and removed `UnconfiguredStatus` and `ConfiguredStatus`. The trial stopped and its edits were reverted.

That is a historical **FAIL**, not a current reproduction. Its patch is recorded as `artifacts/WF05/designer/trial.patch`, SHA-256 `a72a95f262ea1544d7f215912b4542df95dcca898a543061972b8f61b7fa5b877`. A new run must record its own checkout, temporary delta and IDE identity.

Source inspection at the baseline establishes:

- `WorkbenchForm.cs`, `WorkbenchForm.Designer.cs` and `WorkbenchForm.resx` are the repository's only Designer triplet.
- `WorkbenchForm.cs` reads two status keys using `ComponentResourceManager(typeof(WorkbenchForm))`.
- `Program.ReadMessage` reads eight startup/configuration keys from `MyWHMS.WinForms.Views.WorkbenchForm` using `ResourceManager`.
- `InitializeComponent` also reads `UnconfiguredStatus` for the initial status label; that reference must be addressed when the runtime key moves.
- Separate `BindingStrings`, `DocumentStrings`, `MasterStrings`, `PurchaseStrings`, `ShellStrings` and `WarehouseStrings` already exist.
- The application project has no explicit `Form` subtype metadata. `ShellForm` opens the representative preview through its parameterized constructor.

The ownership problem is established by source and the historical save observation. The eight additional startup keys are exposed to that ownership problem; this document does not claim their deletion was observed. Exact serializer normalization and current-IDE reproduction remain to be checked.

## 3. Application resource contract

Create these two files under `src/MyWHMS.WinForms/Resources/`:

| File | Responsibility |
| --- | --- |
| `ApplicationStrings.resx` | Application-owned neutral string resource set containing the ten existing runtime messages below. |
| `ApplicationText.cs` | Small internal accessor using only .NET Framework base class library resource/culture APIs. |

Move the following keys with their exact existing Vietnamese values. Preserve punctuation, line breaks and placeholders; no wording or translation expansion is part of the migration.

| Key | Runtime consumer | Format arguments |
| --- | --- | --- |
| `UnconfiguredStatus` | `WorkbenchForm` | None |
| `ConfiguredStatus` | `WorkbenchForm` | None |
| `InvalidArguments` | `Program` | None |
| `ProbeFailure` | `Program` | None |
| `StartupFailure` | `Program` | None |
| `StartupErrorTitle` | `Program` | None |
| `ConfigurationInvalidJson` | `Program` | `{0}` source file; `{1}` configuration key |
| `ConfigurationInvalidEndpoint` | `Program` | `{0}` source file; `{1}` configuration key |
| `ConfigurationTooLarge` | `Program` | `{0}` source file; `{1}` configuration key |
| `ConfigurationUnreadable` | `Program` | `{0}` source file; `{1}` configuration key |

The accessor contract is `internal static class ApplicationText` with `internal static string Get(string key)`. Resolve `MyWHMS.WinForms.Resources.ApplicationStrings` from the accessor's assembly using `CultureInfo.CurrentUICulture`. Preserve the existing empty-string fallback for a missing key. Required-key tests must reject empty/missing required messages, so this fallback cannot hide a migration defect.

Use the embedded resource set. Do not read loose `.resx` files at runtime, introduce a service provider or load resources through the `WorkbenchForm` type. No WinForms, Krypton, configuration, logging or HTTP initialization belongs in this accessor.

Update `Program.ReadMessage` and the Form's runtime status assignment to use it. Keep `Program`'s existing configuration-error switch and formatting boundary. Preserve `WriteSafeError`'s best-effort catch and the early argument/probe paths: unavailable optional UI dependencies must not change promised exit codes or create a modal diagnostic window.

A minimal `internal` visibility seam for the existing `Program.FormatConfigurationError` is allowed for direct regression through the current test assembly friendship. Preserve its body and formatting semantics; do not move this formatter into `ApplicationText` or add a formatting service. Assert the four actual error mappings and safe source/key guidance without reflection or dialog automation.

Verify the built assembly contains `MyWHMS.WinForms.Resources.ApplicationStrings.resources` and that all ten keys resolve from that assembly. Folder names or source XML alone do not prove the emitted manifest name. Keep the accessor's filename distinct from the resource filename and inspect effective resource metadata before adding any naming override.

The neutral messages remain Vietnamese. A `vi-VN` read and fallback from an unsupported UI culture must return the existing neutral text. This is fallback qualification, not new English localization. Restore culture after tests and isolate culture-changing assertions.

The Owner subsequently approved [WF-L10N-01](2026-12-11-wf-l10n-01-client-languages.md), documented on the same PR but implemented after this resource-ownership work. `en-US` is unsupported only at the Designer-only stage. Once WF-L10N-01 adds English resources, update its expectations to real English and use another unsupported culture (for example `fr-FR`) for neutral-fallback checks. Preserve the original neutral values and Designer ownership; English translation coverage belongs to L10N-01..08.

The subsequently approved [WF-ICON-01](2026-12-11-wf-icon-01-ribbon-navigation.md) follows this ownership boundary with raw neutral PNG resources outside Form .resx. Its UI-only image loader does not enter Program's BCL-only early message path. Icon qualification preserves this defect's separate history; repeat Designer checks if an actual implementation delta touches Designer-owned inputs.

## 4. Designer-owned data and project metadata

`WorkbenchForm.resx` remains available for resources represented by the Form/control graph. `InitializeComponent` remains the Designer's layout/initialization boundary. Remove its stale read of the migrated `UnconfiguredStatus` key and establish a serializer-supported initial status value, such as a normal `configurationStatus.Text` property resource. Runtime status still comes from `ApplicationText`.

Do not leave hand-maintained references to the ten application keys in Designer-owned code or reinsert those keys after every save. Do not add post-build key restoration, a pre-commit repair hook or a catch-all resource fallback chain.

Add the explicit subtype using the SDK's existing file items:

```xml
<Compile Update="Views\WorkbenchForm.cs">
  <SubType>Form</SubType>
</Compile>
```

Add `DependentUpon` metadata for the Designer/resource files only where needed for reliable IDE nesting or recognition. Use `Update`, not duplicate `Include` entries over implicit SDK items. Do not apply a global resource-naming convention change to solve this Form's metadata.

The current hand-authored resource keys include collection values such as `Selection.First`/`Second` and `List.Text`/`TextPurpose`. The Designer may normalize their representation. Review the resulting control values, collection order and current references; do not require obsolete Designer-owned key names to survive when their meaning is preserved.

If `Localizable`, `ApplyResources` or generated property assignments change during the real save, record and review the complete delta. Retain resource-backed localization of the representative captions and accessibility text. Do not switch localization off merely to avoid a resource diff. A changed key name alone is neither a defect nor proof of preservation.

## 5. Behavioral invariants through serialization

- Parameterless construction remains local and works without DI, configuration files, credentials or network calls.
- Configured/unconfigured runtime status uses the correct application message. Captions and `AccessibleName` values remain meaningful and localized.
- ComboBox entries and ListView rows/subitems retain their values, order and read-only behavior.
- `AutoScaleMode.Dpi` and the `96F, 96F` design baseline remain correct. Do not accept a new `Font` scale baseline silently.
- The centralized Segoe UI `10.5pt` font and palette ownership remain intact. `AppForm.Font` already hides serialization deliberately; do not add per-control font overrides to suppress a Designer issue.
- Table layout, docking, minimum-size scrolling and tab order remain usable after the selected harmless edit.
- Text binding and Reset still work. Disposal retains `DetachBindings`, command-event unsubscription and binding cleanup; generation must not silently erase the current `Dispose(bool)` behavior.

A needed change to shared `AppForm`, `AppUserControl` or `ClientTheme` broadens the impact. Record its reason and qualify representative consumers before claiming this remains a one-Form change.

## 6. Acceptance matrix

All new cases start **NOT_VERIFIED**. Historical WF-05 save preservation remains **FAIL** until a distinct follow-up result exists; historical evidence is never overwritten.

| Case | Observable acceptance | Required evidence |
| --- | --- | --- |
| DES-01 | `View Designer`/`Shift+F7` opens the Form using committed metadata, with representative Krypton controls. | Actual recorded Visual Studio session; no temporary project fix. |
| DES-02 | Two dirty edit/Save/close/reopen cycles preserve the application-owned key/value/placeholder map, while each intended layout change survives reopen. | Before/after maps and reviewed semantic diffs for both cycles. |
| DES-03 | The assembly built after save resolves all ten messages with original text, valid placeholders and current-UI-culture/neutral fallback. | Focused resource tests on the post-save build. |
| DES-04 | The actual preview renders configured/unconfigured status, captions, accessibility names and ComboBox/ListView collections correctly; parameterless construction is local-only. | Hosted STA assertions plus representative preview observations. |
| DES-05 | Font, DPI, layout/scrolling, Reset/binding and disposal cleanup survive serialization. | Generated-diff review, hosted behavior checks and actual preview observations. |
| DES-06 | Staged diagnostics contain useful localized text and preserve exit `64`/nonzero, no modal window and incomplete-dependency behavior. | Existing package harness against the fresh post-save stage. |
| DES-07 | Locked build, affected tests and normal PR CI succeed on their exact recorded candidate/input identities. | Build/test receipts and CI run/job/attempt; these alone do not prove Designer. |
| DES-08 | The receipt separates clean SHA, dirty trial patch/digest, actual IDE observations, package identities and PR CI. | Complete evidence with honest PASS/FAIL/NOT_VERIFIED dispositions. |

Passing these cases qualifies the recorded Designer/resource scope only. It does not close G-FOUNDATION or other product gates while their other cases remain open. Windows/VS builds, display scales or monitor configurations not exercised remain unqualified.

## 7. Focused verification design

Add `ApplicationResourceTests` under `tests/MyWHMS.Client.Tests/Bootstrap/` and hosted `WorkbenchDesignerTests` under `tests/MyWHMS.Client.Tests/Binding/`, using the existing Unit suite and STA infrastructure.

Resource assertions must read the built resource set and compare the required messages/placeholder behavior against an independent expected contract. Verify missing required keys fail the test; a source XML count or a dictionary derived only from the resource under test is insufficient. A bounded temporary missing-key control may demonstrate detection, with its patch reverted before candidate qualification.

Hosted assertions cover both Form constructors, real rendered values, collection contents, Reset and disposal. They supplement the real IDE trial; constructing a Form or running a serializer in a test does not reproduce Visual Studio Save.

Extend the existing `PackageProbeTests` assertions to check the expected localized diagnostics through the existing bounded capture. Its sanitized `stderr.txt` already preserves the trusted fixed messages. Preserve the harness's redaction and exit/window assertions; do not add a new capture facility unless an actual limitation requires it.

Use one post-save locked build and fresh short-path package for the focused suites and PackageProbe. The existing workflow still supplies its standard required checks. Full backend/first-flow execution is unnecessary for the bounded resource migration; document any reused evidence with its original SHA and full delta.

## 8. Review, evidence and follow-up

Follow the [laptop procedure](../../acceptance/WF-DESIGN-01-LAPTOP.md) for two real dirty saves, inspection and post-save verification. Preserve the complete Designer delta, including IDE solution changes, before deciding which normalization belongs in the implementation.

Legitimate normalization may be committed after review. Deliberate trial layout edits remain identified and are restored through a controlled change when not intended for the product. Any final source change must be reflected in build/test input identity; do not relabel a dirty-trial result as execution of a later clean commit.

Closeout records design approval, implementation, actual local/IDE qualification, independent review, PR CI, authorized merge/main CI and Owner acceptance separately. The documentation PR authorizes no product-gate PASS or release.

## 9. Primary references

- [Windows Forms Designer overview](https://learn.microsoft.com/en-us/visualstudio/designers/windows-forms-designer-overview?view=vs-2022): Microsoft warns that edits to a Form .resx outside Designer can be lost.
- [ResourceManager.GetString](https://learn.microsoft.com/en-us/dotnet/api/system.resources.resourcemanager.getstring?view=netframework-4.8.1): UI culture, fallback and missing-key behavior.
- [Resource manifest naming](https://learn.microsoft.com/en-us/dotnet/core/resources/manifest-file-names): SDK naming and item metadata; confirm the actual net48 output rather than treating documentation for another target as execution evidence.
- [Windows Resource Localization Editor](https://learn.microsoft.com/en-us/dotnet/framework/tools/winres-exe-windows-forms-resource-editor): Form localization and Designer property resource boundaries.

These references explain mechanisms. The observed deletion is the repository's WF-05 result; no general claim that every Visual Studio version deletes every custom key is required for this remediation.
