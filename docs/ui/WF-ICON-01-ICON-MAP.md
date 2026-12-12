# WF-ICON-01 icon map and source contract

Date: 2026-12-11 (Asia/Bangkok). Owner direction: **A — Fluent UI System Icons**, compact icons with text on the current Ribbon and navigation. The implemented inventory and asset provenance are recorded in the [manifest](../../src/MyWHMS.WinForms/Resources/Icons/icons.manifest.json). Use the evidence for actual visual and package dispositions.

Read the [specification](../superpowers/specs/2026-12-11-wf-icon-01-ribbon-navigation.md), [implementation plan](../superpowers/plans/2026-12-11-wf-icon-01-ribbon-navigation.md), [laptop procedure](../acceptance/WF-ICON-01-LAPTOP.md), [evidence](../acceptance/evidence/WF-ICON-01.md) and [UI design system](UI_DESIGN_SYSTEM.md). The original source review remains identifiable below.

## 1. Inventory identity and mapping rules

Baseline application source is `b5a4226cd01991fd5f2f484ddba7c4b1cb78e601`, read from documentation branch `2af54e76944122e3d24c9f61350473f603fc7ebc`. [ShellForm](../../src/MyWHMS.WinForms/Views/ShellForm.cs) constructs 15 always-present Ribbon buttons plus conditional UpdateCheck; [NavigationPane](../../src/MyWHMS.WinForms/Views/NavigationPane.cs) constructs seven roots and up to 39 permitted leaves. That source review counted 62 scoped slots. The implementation base adds the accepted UiLanguage command, for 63 slots across 20 shared glyphs.

- A stable application map key identifies a slot: `Ribbon.<command key>`, `NavRoot.<root key>` or `NavLeaf.<route key>`. A separate `IconId` selects an image. Never derive either identity from translated text, display order or the currently visible permission snapshot.
- Preserve the existing caption lookup through [ShellText](../../src/MyWHMS.WinForms/Views/ShellText.cs): ShellStrings, MasterStrings, PurchaseStrings and WarehouseStrings. The caption-key columns below describe that existing lookup; they are not new literal captions.
- Preserve every leaf's original string `Tag` and every click/Enter handler. Root nodes remain non-navigating; adding a stable image key must not give them a route. Image assignment cannot grant permission, create a page, invoke a command or rebind an editor.
- Related screens deliberately share a simple semantic image and keep their full text label. No tiny badge, unique image per entity, Filled selection variant or new Ribbon group is required.
- Regular is the baseline. Retain existing selected-row/background and keyboard-focus treatment. Set both tree ImageKey and SelectedImageKey. They can use the same IconId; a selected-foreground variant is allowed when needed for contrast. Keep the glyph legible in focused and unfocused selection states.

## 2. Complete Ribbon map

Each slot uses `ShellText.T(caption key)`. Group names are resource keys, not additional icon targets. The application currently fixes groups to Medium; this change adds small images without switching to a large-button Ribbon.

| Stable map key | Existing group key | Caption key | IconId | Existing behavior retained |
| --- | --- | --- | --- | --- |
| `Ribbon.Documents` | Catalogue | `Documents` | Document | Open local Documents catalogue. |
| `Ribbon.Master` | Catalogue | `Master` | Catalogue | Open local Master catalogue. |
| `Ribbon.Preview` | Catalogue | `Preview` | Preview | Open the local WorkbenchForm preview. |
| `Ribbon.MasterBrowse` | MasterPurchasing | `MasterBrowse` | Catalogue | Existing session dialog/navigation behavior. |
| `Ribbon.New` | Work | `New` | New | Existing active-page New dispatch. |
| `Ribbon.Save` | Work | `Save` | Save | Existing active-page eligibility and Save dispatch. |
| `Ribbon.Close` | Work | `Close` | Close | Existing active-page close guards. |
| `Ribbon.Light` | View | `Light` | ThemeLight | Apply the existing light palette. |
| `Ribbon.Dark` | View | `Dark` | ThemeDark | Apply the existing dark palette. |
| `Ribbon.Panel` | View | `Panel` | Navigation | Reveal the existing navigation pane. |
| `Ribbon.BindingNative` | BindingTrial | `BindingNative` | Preview | Open the existing binding trial page. |
| `Ribbon.BindingRibbonLoad` | BindingTrial | `BindingRibbonLoad` | Refresh | Special button; preserve scoped command binding and disabled state. |
| `Ribbon.UiLanguage` | UiPreferences | `UiLanguage` | Language | Existing next-start language dialog and Ctrl+Shift+L. |
| `Ribbon.LayoutSave` | UiPreferences | `LayoutSave` | Save | Save only permitted layout/preferences. |
| `Ribbon.Reset` | UiPreferences | `Reset` | Refresh | Existing reset-layout handler and explicit reset caption. |
| `Ribbon.SessionTitle` | MasterPurchasing | `SessionTitle` | Account | Open the existing session dialog. |
| `Ribbon.UpdateCheck` | UpdateTitle | `UpdateCheck` | Update | Only when updater is provided; preserve Ctrl+Shift+U and all update guards. |

Update is reserved for the application-update command and uses a distinct glyph from Refresh for data/trial loading. Preserve the existing explicit captions and handlers; sharing Refresh with layout reset does not turn reset into data reload.

## 3. Complete baseline navigation map

Roots use their listed resource key as caption. The seven roots are constructed even when the associated permission-filtered child list is empty; icons do not change that policy.

| Stable map key | Caption key | IconId |
| --- | --- | --- |
| `NavRoot.Catalogue` | `Catalogue` | Catalogue |
| `NavRoot.MasterPurchasing` | `MasterPurchasing` | Catalogue |
| `NavRoot.PurchaseMenu` | `PurchaseMenu` | Receipt |
| `NavRoot.SalesMenu` | `SalesMenu` | Shipment |
| `NavRoot.WarehouseMenu` | `WarehouseMenu` | Stock |
| `NavRoot.SupportMenu` | `SupportMenu` | Account |
| `NavRoot.AdministrationMenu` | `AdministrationMenu` | Settings |

Every leaf row below preserves `Tag = route key`. Caption keys prefixed with MasterPage are intentional: purchasing and sales masters use that prefix, whereas administration uses the unprefixed keys.

| Root key | Stable map key / unchanged route suffix | Existing caption key | IconId |
| --- | --- | --- | --- |
| Catalogue | `NavLeaf.Documents` | `Documents` | Document |
| Catalogue | `NavLeaf.Master` | `Master` | Catalogue |
| Catalogue | `NavLeaf.New` | `New` | New |
| MasterPurchasing | `NavLeaf.Warehouse` | `MasterPageWarehouse` | Stock |
| MasterPurchasing | `NavLeaf.ProductGroup` | `MasterPageProductGroup` | Catalogue |
| MasterPurchasing | `NavLeaf.UnitMeasure` | `MasterPageUnitMeasure` | Catalogue |
| MasterPurchasing | `NavLeaf.Product` | `MasterPageProduct` | Stock |
| MasterPurchasing | `NavLeaf.ProductUnitConversion` | `MasterPageProductUnitConversion` | Catalogue |
| MasterPurchasing | `NavLeaf.VendorGroup` | `MasterPageVendorGroup` | Account |
| MasterPurchasing | `NavLeaf.VendorCategory` | `MasterPageVendorCategory` | Account |
| MasterPurchasing | `NavLeaf.Vendor` | `MasterPageVendor` | Account |
| MasterPurchasing | `NavLeaf.VendorContact` | `MasterPageVendorContact` | Account |
| MasterPurchasing | `NavLeaf.Tax` | `MasterPageTax` | Settings |
| MasterPurchasing | `NavLeaf.CompanySettings` | `MasterPageCompanySettings` | Settings |
| MasterPurchasing | `NavLeaf.NumberSequence` | `MasterPageNumberSequence` | Settings |
| PurchaseMenu | `NavLeaf.PurchaseOrderList` | `PurchaseOrderList` | Document |
| PurchaseMenu | `NavLeaf.PurchaseReceiptList` | `PurchaseReceiptList` | Receipt |
| PurchaseMenu | `NavLeaf.PurchaseInventory` | `PurchaseInventory` | Stock |
| SalesMenu | `NavLeaf.SalesOrderList` | `SalesOrderList` | Document |
| SalesMenu | `NavLeaf.SalesDeliveryList` | `SalesDeliveryList` | Shipment |
| SalesMenu | `NavLeaf.CustomerGroup` | `MasterPageCustomerGroup` | Account |
| SalesMenu | `NavLeaf.CustomerCategory` | `MasterPageCustomerCategory` | Account |
| SalesMenu | `NavLeaf.Customer` | `MasterPageCustomer` | Account |
| SalesMenu | `NavLeaf.CustomerContact` | `MasterPageCustomerContact` | Account |
| WarehouseMenu | `NavLeaf.WarehouseTransferList` | `WarehouseTransferList` | Shipment |
| WarehouseMenu | `NavLeaf.StockCountList` | `StockCountList` | Checklist |
| WarehouseMenu | `NavLeaf.StockAdjustmentList` | `StockAdjustmentList` | Stock |
| WarehouseMenu | `NavLeaf.CommercialReturnList` | `CommercialReturnList` | Receipt |
| WarehouseMenu | `NavLeaf.Attachments` | `Attachments` | Attachment |
| SupportMenu | `NavLeaf.PersonalProfile` | `PersonalProfile` | Account |
| SupportMenu | `NavLeaf.PersonalTodo` | `PersonalTodo` | Checklist |
| AdministrationMenu | `NavLeaf.Role` | `Role` | Access |
| AdministrationMenu | `NavLeaf.User` | `User` | Account |
| AdministrationMenu | `NavLeaf.UserWarehouseGrant` | `UserWarehouseGrant` | Access |
| AdministrationMenu | `NavLeaf.UserRole` | `UserRole` | Access |
| AdministrationMenu | `NavLeaf.RolePermission` | `RolePermission` | Access |
| AdministrationMenu | `NavLeaf.UserPermission` | `UserPermission` | Access |
| AdministrationMenu | `NavLeaf.Language` | `Language` | Language |
| AdministrationMenu | `NavLeaf.Translation` | `Translation` | Language |

### Permission and lifecycle boundary

The complete union comes from ShellForm.UpdateSessionStatus plus [MasterDefinitions](../../src/MyWHMS.WinForms/Integration/MasterDefinitions.cs), [PageContent.DocumentPage](../../src/MyWHMS.WinForms/Views/PageContent.cs), [WarehouseWorkflow.Kinds](../../src/MyWHMS.WinForms/Integration/WarehouseContracts.cs) and [AssignmentKind](../../src/MyWHMS.WinForms/Integration/AccessAssignments.cs). Preserve their existing predicates:

- Purchasing/sales/administration master leaves require the relevant definition's CanList result; purchase/sales/warehouse lists retain their existing Allows checks. PurchaseInventory retains its inventory-or-dashboard read rule.
- Attachments requires both Owners and List; profile requires Retrieve and Todo requires List. Assignment leaves require their assignment List permission and the existing User/Role list prerequisite.
- Language requires Language/List; Translation is nested under that check and also requires Translation/List. These are backend administration pages, not the local UI-language preference.

Coverage tests inspect the declared union and exercise hosted permitted/absent-node cases. Do not manufacture extra production nodes, relax authorization or fetch extra backend records to obtain an icon screenshot. Rebuild/repopulate nodes only as the existing lifecycle requires. Image-only refresh preserves selection, expansion, Tag, focus and command eligibility; existing explicit theme/reset behavior remains authoritative, including ApplyTheme's current ExpandAll for the tree it finds. Do not add a new collapse/expand policy as part of image assignment.

### Conditional WF-L10N-01 addition

Reserve semantic IconId `Language` for the future local UI-language command. A proposed `Ribbon.UiLanguage` slot is outside the baseline count and is activated only when WF-L10N-01 supplies the actual command and resource key. Reconcile the map to that implementation; do not add a dummy command or confuse it with NavLeaf.Language/Translation. Both UI cultures use the same neutral image assets. Before localization implementation, English layout remains NOT_VERIFIED.

## 4. Source candidates and twelve-icon pilot

Source repository: [microsoft/fluentui-system-icons](https://github.com/microsoft/fluentui-system-icons). Immutable candidate revision: [`e4d15eae757a9b04c9b22186c0b1806f7a7134cc`](https://github.com/microsoft/fluentui-system-icons/commit/e4d15eae757a9b04c9b22186c0b1806f7a7134cc), obtained from the official main-branch API on 2026-12-11. The commit records author time 2026-12-10T15:56:45Z. Implementation uses that revision, not a moving main/latest reference; changing the pin requires a reviewed manifest/source delta.

The following 20 candidate files were confirmed at that exact revision. Every row also has an existing native-20 Regular counterpart in the same directory. The table records the native-16 Git blob identity; SHA-256 of actual vendored bytes belongs in the implementation manifest. All inspected native-16 SVGs have a 16×16 viewBox and none/#212121 fills; this source check does not establish rendered contrast or small-size legibility. [Pinned SVG package contract](https://github.com/microsoft/fluentui-system-icons/blob/e4d15eae757a9b04c9b22186c0b1806f7a7134cc/packages/svg-icons/README.md).

| IconId | Stable assetStem | Trial stage | Exact repository path for native 16 | Git blob SHA |
| --- | --- | --- | --- | --- |
| New | `new` | Pilot | `assets/Add/SVG/ic_fluent_add_16_regular.svg` | `9cc86ab9e042c0babde1ed06b1fb24902579c7b4` |
| Save | `save` | Pilot | `assets/Save/SVG/ic_fluent_save_16_regular.svg` | `6c52ab27762cdcf68d37ee4d86cf1bc737642088` |
| Close | `close` | Pilot | `assets/Dismiss/SVG/ic_fluent_dismiss_16_regular.svg` | `947052e8660f0f7d7560976ae3b30d58e8b43433` |
| ThemeLight | `theme_light` | Pilot | `assets/Weather Sunny/SVG/ic_fluent_weather_sunny_16_regular.svg` | `63ef6ac7ceebed94c45337fe3d75669442f8daf9` |
| ThemeDark | `theme_dark` | Pilot | `assets/Weather Moon/SVG/ic_fluent_weather_moon_16_regular.svg` | `600b15efc97980554cafbdbb815c65f9f4caad7f` |
| Navigation | `navigation` | Pilot | `assets/Panel Left/SVG/ic_fluent_panel_left_16_regular.svg` | `023b1ef8f3ce75246358847389a5b5f662daae78` |
| Refresh | `refresh` | Pilot | `assets/Arrow Sync/SVG/ic_fluent_arrow_sync_16_regular.svg` | `396bf17bdc83ebd3f9ea972f580292a26ec83cb5` |
| Stock | `stock` | Pilot | `assets/Box/SVG/ic_fluent_box_16_regular.svg` | `160b03df159223b11655d6342528abfc5bc39671` |
| Receipt | `receipt` | Pilot | `assets/Receipt/SVG/ic_fluent_receipt_16_regular.svg` | `c2118a59a78055093a0545a8da808068e384a894` |
| Shipment | `shipment` | Pilot | `assets/Vehicle Truck/SVG/ic_fluent_vehicle_truck_16_regular.svg` | `2697a9fdf762a151c2a45e1e972e38e1a685d33e` |
| Account | `account` | Pilot | `assets/Person/SVG/ic_fluent_person_16_regular.svg` | `36e14c9ddcb8932d9017bcc9f966459cfb42651e` |
| Settings | `settings` | Pilot | `assets/Settings/SVG/ic_fluent_settings_16_regular.svg` | `2c58acfa60e5ca26102738e60a7cb8530caeef0e` |
| Catalogue | `catalogue` | Full set | `assets/Folder/SVG/ic_fluent_folder_16_regular.svg` | `5fe07b42903656404d67da33aa6b209210150c97` |
| Document | `document` | Full set | `assets/Document/SVG/ic_fluent_document_16_regular.svg` | `516039d175af6b7a79023bee8a1cd6321c0609f6` |
| Preview | `preview` | Full set | `assets/Eye/SVG/ic_fluent_eye_16_regular.svg` | `6e867cfad4e6bc85951d45411d685510f0e3fe2c` |
| Access | `access` | Full set | `assets/Shield Keyhole/SVG/ic_fluent_shield_keyhole_16_regular.svg` | `df3880c97ddaba79d58f01bbf6720d3ee020e646` |
| Language | `language` | Full set | `assets/Translate/SVG/ic_fluent_translate_16_regular.svg` | `3cdc499598e0b7de99541ca893d6e9539e45184d` |
| Attachment | `attachment` | Full set | `assets/Attach/SVG/ic_fluent_attach_16_regular.svg` | `cb82c6e8f7dc886c781a16f5be3cc6a7cd56e63f` |
| Checklist | `checklist` | Full set | `assets/Clipboard Task/SVG/ic_fluent_clipboard_task_16_regular.svg` | `7421b72342b59c555dcc9d405a5d4a4d509abddb` |
| Update | `update` | Full set | `assets/Arrow Download/SVG/ic_fluent_arrow_download_16_regular.svg` | `1d8f539c62bb274091fed759b639880a89e352bf` |

The twelve Pilot rows are the initial 8–12 representative trial: New/Save/Close, both theme actions, navigation, refresh, stock, receipt, shipment, account and settings. Trial these actual glyphs in the real Ribbon/tree, with ordinary, disabled and selected states where the existing surface supports them. Source availability is not permission to skip this trial.

After the representative trial is accepted, review the remaining eight glyphs and finish the full manifest before broad application. Their pending full-set status does not exclude any current slot from acceptance. Record all substitutions and review their affected mappings; keep labels when shared icons intentionally express a broad category.

The upstream contract says not every icon has every native size/style, and Color is deprecated. These chosen rows have native 16 available, so no size fallback is currently needed. Prefer native-16 optical artwork for a 16-logical-pixel slot and render it directly to the required physical DPI size; do not enlarge a previously rasterized 16px PNG. Using a native-20 optical drawing instead is an explicitly reviewed pilot alternative rendered to the same 16-logical-pixel slot, never an automatic 125%-DPI substitution. A future fallback for missing native-16 artwork also needs explicit visual approval within that trial. Do not silently mix Color/Light/Filled families or infer paths by filename convention alone.

## 5. Neutral assets, export and reproducibility

The approved implementation stores only the selected source subset and generated outputs under `src/MyWHMS.WinForms/Resources/Icons/Source/` and the flat `Generated/<assetStem>_<variant>_<physicalSize>.png`, with `icons.manifest.json` alongside. Use the explicit lower-ASCII assetStem values above, variants `light`/`dark` and, only when required, `light_selected`/`dark_selected`; physical sizes are 16/20/24/32 for the approved 16-logical-pixel baseline. Embed the committed PNGs explicitly with stable LogicalName values and `WithCulture=false`; the `Views/UiIcons.cs` owner resolves those neutral manifest names. There is no icon resource family per language and no icon data in WorkbenchForm.resx. Preserve original SVG bytes under Source with narrow asset-specific text/binary rules if necessary; do not normalize upstream bytes through the general BOM/CRLF convention or change unrelated repository formats.

`scripts/icons/Export-UiIcons.ps1` is an explicit developer operation. Select and pin a renderer during implementation, recording its exact version and executable/package SHA-256 before the first export. The adopted renderer is resvg-js 2.6.2 for Windows x64. The manifest pins its archive SHA-256 and export settings. Normal builds consume committed PNGs and do not run a generator, access the network or require Node, an icon font, an SVG engine or a new UI framework in the installed application.

The full selection/export manifest must record:

- IconId and covered stable map keys; upstream repository, immutable revision, exact original path and source SHA-256; source optical size/style and locally retained source path.
- Original and transformed fills/strokes, chosen theme/selected-foreground colors, target pixel dimensions, transparent-background/alpha settings and rasterization/color-profile settings. Preserve original source bytes and geometry; record export transformations rather than editing away an unexplained rendering failure.
- Renderer identity/version/digest, script revision, complete arguments/options and deterministic metadata/encoding policy; output path, stable embedded resource name, PNG SHA-256, pixel dimensions and applicable theme/state.
- Trial decision and evidence reference for each final glyph, including any deliberate shared meaning or size fallback. A manifest row without a real output hash and visual disposition is not final selection.

Generate the bounded matrix needed by the approved logical size and supported DPI/palettes, including a selected-foreground image only when necessary. Use the existing highlight/focus treatment first. Krypton owns disabled rendering; do not pre-wash a bitmap and then apply a second disabled transformation. Qualify that behavior against the exact pinned controls. Avoid an unbounded runtime color/size cache. Repeat export with the same inputs and verify identical output hashes; if the selected renderer embeds unstable metadata, resolve that deterministic-export issue and record the exact normalization.

## 6. License and adoption gate

The pinned upstream [LICENSE](https://github.com/microsoft/fluentui-system-icons/blob/e4d15eae757a9b04c9b22186c0b1806f7a7134cc/LICENSE) is MIT (Microsoft copyright), Git blob `bc9c36b28f467f7006c4e5f1be4ca0a1a0b895f3`. The repository also contains [NOTICE](https://github.com/microsoft/fluentui-system-icons/blob/e4d15eae757a9b04c9b22186c0b1806f7a7134cc/NOTICE), Git blob `c67aa7958e681d0fd131167c0b47992cee30dbdb`. Retain both unchanged with the selected asset provenance at implementation and include applicable attribution in the existing dependency-notice/package process. These Git blob identities are not SHA-256 file digests; record actual copied-file SHA-256 values when vendoring.

The implementation includes the curated artwork, license copies and exporter. Before implementation acceptance:

1. Reconcile every registered Ribbon button, all seven root definitions and the complete route-definition union against this map at the actual implementation candidate. Include the special BindingRibbonLoad button and an updater-present fixture. New or removed routes update the inventory; historical counts cannot mask an unmapped slot.
2. Require exactly one valid mapping per in-scope stable key and an actual manifest/resource entry for every referenced IconId/variant/size. Missing mappings, duplicate keys, missing/empty images and accidental culture-dependent embedding fail affected build tests. If an image is unavailable at runtime, retain the caption/action with text-only rendering; never substitute an unrelated glyph or hide the command. That recovery behavior cannot pass release completeness.
3. Verify the compiled/staged application resolves the same neutral images under both UI cultures when available, with no source-directory or renderer dependency. Compare genuine VI/EN text independently under WF-L10N-01.
4. Record the full asset selection, reproducible export, actual Windows Ribbon/tree theme/DPI observations, unchanged route/permission/command behavior and image-list/image-owner disposal. Only those executed checks can change their evidence status from NOT_VERIFIED.

Source references above support source availability, naming and licensing. Visual fit, pixel quality, package integration, lifecycle safety and actual permissions remain implementation qualification under the WF-ICON-01 acceptance matrix.
