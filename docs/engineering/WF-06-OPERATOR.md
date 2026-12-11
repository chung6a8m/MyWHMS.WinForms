# WF-06 operator guide

## Prepare and approve a release

Use a local Windows 10/11 x64 installation with .NET Framework 4.8 or later. Run the build steps from the repository using the pinned SDK and PowerShell 7. Use an increasing four-part numeric release version. Keep the build and release receipts together.

```powershell
./scripts/build/Build-Client.ps1 -LockedRestore -ClientVersion 0.1.1.0 -PackageDirectory artifacts/u6/stage
./scripts/distribution/New-ClientRelease.ps1 -PackageDirectory artifacts/u6/stage -BuildReceipt artifacts/build/Release/build-receipt.json -Archive artifacts/u6/client.zip
```

The release packager emits the ZIP and `client.zip.feed.json`. A local ZIP produces an explicit `file:///` catalog. For a separately authorized hosted release, pass the exact HTTPS ZIP address using `-PackageUri`. The client follows the configured address without redirects or application credentials.

Verify the source and build receipts, the release ZIP SHA-256 and the backend pairing before approving the catalog. Distribute the approved SHA-256 and catalog via the organization's authenticated release process. Place that approved catalog in the user's data directory under the name `update-feed.json`. A catalog retrieved alongside a ZIP from an untrusted location cannot authorize it. The current pairing identifies the backend source revision included in the release metadata. The operator matches that revision to the deployed backend contract before approval.

## Install and launch

Run the following with an ordinary Windows token. Use the SHA-256 obtained from the approved release record. The installation command returns the executable path, user-data directory and installed version.

```powershell
./scripts/distribution/Manage-ClientInstallation.ps1 -Action Install -Archive path/to/client.zip -ExpectedSha256 <approved-sha256>
./scripts/distribution/Manage-ClientInstallation.ps1 -Action Launch
```

Use the stable `Launch` command for a shortcut or daily launch. Its default root is `%LOCALAPPDATA%\Programs\MyWHMS.WinForms`. App files live in `versions\<slot>` within that root. `active.txt` selects the current slot. The application holds an exclusive installation lease for its lifetime. Use `-InstallRoot` consistently when operating a separate dedicated local directory. A custom installation isolates its settings, layout, logs and catalog under `%LOCALAPPDATA%\MyWHMS.WinForms\Installations\<id>`. The default installation uses `%LOCALAPPDATA%\MyWHMS.WinForms` directly.

In the Ribbon, choose **Kiểm tra cập nhật** or press Ctrl+Shift+U, review the version and backend pairing, and confirm the restart. Follow the normal Save / Discard / Cancel prompt for unsaved pages. Reconcile in-flight and uncertain commands before trying again. The transfer dialog supports cancellation. A transfer or validation failure leaves the current Workbench available.

Onova stages the ZIP and updater outside the installed binary slots at `%LOCALAPPDATA%\Onova\MyWHMS.WinForms-<id>`. Its external process copies into a fresh slot, then restarts the application. The candidate checks its installed file hashes before opening Workbench. When Workbench is shown, it records the rollback link in `<slot>.previous` before atomically replacing `active.txt`. The active slot selects its rollback link. The session, drafts and submitted-operation tuples live in RAM. A fresh process starts with a new session.

## Recover a failed copy or startup

Wait for the registered update process to exit and close any MyWHMS windows normally. Review the Onova `Log.txt` and retain it with the release receipts. If a copy or startup failed before switching the active pointer, run the following. `Recover` clears the abandoned attempt while preserving the previously active binary directory and user data.

```powershell
./scripts/distribution/Manage-ClientInstallation.ps1 -Action Recover
./scripts/distribution/Manage-ClientInstallation.ps1 -Action Launch
```

If the new version activated and then developed a problem, close Workbench and use `-Action RestorePrevious` followed by `-Action Launch`. This selects the retained complete release. To make space after collecting evidence, use `-Action Prune -Slot <inactive-slot-id>` for a specific unretained version. The updater allows up to five version directories, including failed attempts and retained rollback files. The maintenance command protects the active and previous slots and blocks pruning during an update.

If the active slot has committed but `pending.json` remains, Workbench can still start that slot. It retries cleanup at startup and before preparing another release. If the marker stays locked, close Workbench normally, release the file lock and run `-Action Recover` to clear it.

## Repeat the isolated Windows trial

Stage two clean locked builds from the same candidate using `-ClientVersion 0.1.0.0` and `-ClientVersion 0.1.1.0` in different package directories. Use the per-run receipts under `artifacts/build/Release/runs`. Pass both package directories and receipts to `scripts/test/Invoke-DistributionTrial.ps1`. Use a new short `-ResultsDirectory` to keep the longest package paths within the local harness limit. The trial runs the packaged probe, forces a destination copy failure with a file lock, exercises recovery, and verifies restart from the outgoing Workbench and restoration through the stable launcher. It also tests activation and fallback across three slots. Use a logged-on Windows desktop and let the trial retain keyboard focus during its update prompts. [WF-06 evidence](../acceptance/evidence/WF-06.md).
