# WF-05 purchase-to-stock walkthrough

Use only a disposable MyWHMS backend and synthetic fixtures. The source-mapped backend revision is `4609ccafcf424718c17a11169769c552f1392ed1`. Record the actual running backend and client/package identities, Windows edition/build, Framework release, architecture, scale, palette and input method. Keep secrets and raw request bodies out of evidence. See the [WF-05 receipt](evidence/WF-05.md) for executed cases.

## Reproduce the automated qualification

From the client root on Windows x64 with the locked SDK, PowerShell 7.4+, SQL Server Express LocalDB and `sqlcmd`, run:

```powershell
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory artifacts/WF05/package
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -ResultsDirectory artifacts/WF05/unit
pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory artifacts/WF05/package -ResultsDirectory artifacts/WF05/package-probe
pwsh -File scripts/test/Invoke-FirstFlowTrial.ps1
```

Provide `-BackendPublish <path>` if the retained WF-02 publish is in a different directory. The runner accepts the recorded backend assembly digest, creates one loopback runtime and disposable database per invocation, and stops only those processes. The test creates synthetic purchasing masters and initial draft POs through the native client adapters, then drives real Krypton Workbench controls on an STA thread against the same backend. The package probe launches the staged binary. Use a new package directory on a rerun and retain prior receipts. To check failure propagation, pass a nonexistent `-Method` and verify both the child test receipt and fixture receipt report FAIL.

## Expected independent values

Use a new warehouse, a synthetic vendor, a physical product with base unit **cái**, and a **thùng** conversion factor of **3**. Use an untaxed PO in the base currency. For a PO of **4.000001 thùng** at **10.000001 per thùng**, receive and post **1.000000 thùng**. The six-decimal result follows from rounding the order line once to **40.000014**, then allocating **3.000000 / 12.000003** of that amount to the receipt. The receipt and its transaction must record **3.000000 cái** and **10.000001**. The displayed acquisition unit cost is **3.333334**. Multiplying that displayed unit cost by 3 gives **10.000002**, so use the booked acquisition amount for the reconciliation.

## Operator steps on the staged client

1. Launch the staged executable with the isolated endpoint configured in a dedicated Windows trial profile. Sign in as an operator with access to the designated warehouse and the necessary purchasing actions. In purchasing master data, verify the vendor, product, base UOM and conversion. A second warehouse must be absent from the operator's warehouse choices.
2. Open the purchase-order list and create two PO tabs. Set the authorized warehouse and vendor in both. In the first tab, add a line and use the in-cell product and UOM lookups. Select **thùng**. Enter `4,000001` and `10,000001` with Vietnamese decimal formatting. In the second tab, use `4,000000` for quantity. Switch tabs and verify the first tab retains its value. Save both, close and reopen the first from the list, and confirm it. Verify reopening an already open record focuses that tab.
3. Open the purchase-receipt list, create a receipt and select the confirmed PO. Add its eligible source line in the grid, select **thùng**, and enter `1,000000`. Save, confirm and post. Retrieve it again and verify the selected PO and source line identities, posted state, base quantity and acquisition value.
4. Open inventory inquiry. In **Stock**, filter to the fixture product and warehouse and verify on-hand **3.000000** and value **10.000001**. Use the same filters in **Movements** for a date range containing the posting and verify net **3.000000**. In **Transactions**, filter by the exact receipt number and confirm the quantity and value against the independent values above. The second PO must retain its own revision and values.
5. Edit the second PO without saving. From the disposable backend administration, revoke the operator's warehouse grant. Refresh the client session and confirm the warehouse is absent and the tab cannot show or save its protected editor. Regrant the same warehouse and explicitly refresh. Verify that the same tab has the unsaved edit and an independent server read still returns the original revision. Save once and verify a single revision advance. Repeat with a controlled connectivity interruption and, where available, an expired ticket followed by same-account sign-in.
6. Verify Save, Discard and Cancel on a dirty tab and at normal application close. A rejected save keeps the tab open. If testing a lost Post acknowledgement, use a disposable transport fixture and block normal close until inspection is complete. An explicit retry requires the original live operation tuple and an eligible inspection result. Verify that failed/uncertain actions did not create another journal entry. On restart, reopen saved records and confirm the unsaved input was lost. Keep updater behavior in its WF-06 scope.

## Platform observations

Repeat representative grid edits with mouse and physical Tab, Shift+Tab, Enter and Esc. Cancel a lookup after typing, reject a partial value such as `4,`, resume the edited cell and check that the prior value or pending text follows the [editor contract](../ui/WORKBENCH_PATTERNS.md). Record Vietnamese IME behavior separately. Inspect light/dark palettes and 100/125/150/200% where available, including a mixed-monitor transition. Follow the [laptop Designer procedure](WF-00-LAPTOP.md) for the representative controls. Record individual unavailable platforms and inputs as NOT_VERIFIED. A programmatic button click or grid key-handler assertion establishes only its automated scope.
