# WF-00 toolchain and foundation behavior

Status: merged foundation, Owner accepted delivered scope. [WF-00 evidence](../acceptance/evidence/WF-00.md) records exact executions, the merge and outstanding Designer/target-desktop qualification. G-FOUNDATION remains OPEN; no toolchain pin change is included.

## Exact inputs

| Input | Selected value / meaning |
| --- | --- |
| Application / tests | SDK-style C#, .NET Framework 4.8 (`net48`), `x64`, explicit `win-x64` RID, C# 12.0, nullable analysis |
| SDK | `10.0.116`, exact `global.json`, roll-forward disabled |
| CLI MSBuild | SDK-supplied MSBuild `18.0.38+70751fcf8` observed in Linux SDK; Windows receipt records actual version |
| Intended IDE | Visual Studio 2022 17.14 with .NET desktop development and .NET Framework 4.8 Developer Pack; Designer remains separately unverified |
| Framework references | `Microsoft.NETFramework.ReferenceAssemblies.net48 1.0.3`, build-only; runtime prerequisite remains .NET Framework 4.8 |
| Krypton five-package tuple | Toolkit / Navigator / Docking / Ribbon / Workspace `110.26.11.334` |
| MediatR | `12.5.0` |
| MVVM / validation | CommunityToolkit.Mvvm `8.4.2`; FluentValidation `11.12.0` |
| DI / configuration | Microsoft.Extensions.DependencyInjection / Configuration / Configuration.Json `10.0.16` |
| JSON / resources | System.Text.Json `10.0.16`; System.Resources.Extensions `9.0.10` |
| Logging | Serilog `4.4.2`; Serilog.Sinks.File `7.0.0` |
| Spreadsheet / updater family | MiniExcel `2.0.1`; Onova `2.6.13`; assembly availability only in WF-00 |
| xUnit | `xunit.v3.mtp-off 4.0.4`, explicit native in-process executable runner |
| IDE test integration | xunit.runner.visualstudio `3.1.5`; Microsoft.NET.Test.Sdk `17.14.1` |
| Script host | PowerShell 7.2+; observed host version belongs in each execution receipt |
| CI image | `windows-2022`; exact image, OS, Framework release, SDK, compiler and installed VS captured during execution |

The SDK targets the client down to `net48`; this is not a change to the application runtime and is not inherited from the backend. [Microsoft's SDK/MSBuild matrix](https://learn.microsoft.com/en-us/dotnet/core/porting/versioning-sdk-msbuild-vs) lists 10.0.100 with minimum VS/MSBuild 17.14 for down-level targeting; later 10.0 feature bands require VS18. The 10.0.1xx choice is the narrow compatibility candidate for the intended VS2022 setup, whose actual Designer must be checked on the laptop. SDK CLI MSBuild and Visual Studio MSBuild are different tools; the recorded CLI build does not pretend it ran the IDE compiler. Official SDK metadata: [10.0 releases](https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json).

The restore graph is independent of the build host: `RuntimeIdentifier=win-x64` is explicit, and `AutomaticallyUseReferenceAssemblyPackages=false` suppresses the SDK's installed-pack-dependent umbrella injection. Both projects keep their exact, build-only `Microsoft.NETFramework.ReferenceAssemblies.net48` reference, whose imported targets supply the targeting pack. This fixes the first Windows CI restore failure, which exposed defaults different from Linux; locked mode stays enabled for qualification.

Central PackageVersion values use exact NuGet ranges, and both real generated `packages.lock.json` files are committed. Transitive packages need not share major versions: MiniExcel 2.0.1 resolves Microsoft.Bcl.AsyncInterfaces / Memory 11.0.0. Do not manually edit the lock or delete transitive assemblies. The System.Resources.Extensions **assembly** version is 9.0.0.10, distinct from its package version; automatic binding redirects are copied to the stage.

## Build and tests

From the repository root in PowerShell on Windows:

```powershell
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory artifacts/WF-00/package
$build = Get-Content artifacts/build/Release/build-receipt.json -Raw | ConvertFrom-Json
pwsh -File scripts/test/Test-BuildInventory.ps1 -ApplicationDirectory (Split-Path $build.appExecutable)
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -ResultsDirectory artifacts/WF-00/unit
pwsh -File scripts/test/Test-RunnerContract.ps1 -Configuration Release
pwsh -File scripts/test/Test-LockedRestore.ps1
pwsh -File scripts/test/Test-EvidenceIntegrity.ps1 -Configuration Release # clean fresh-package build only
pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory artifacts/WF-00/package -ResultsDirectory artifacts/WF-00/package-probe
```

For the routine compile/Unit loop, omit `-PackageDirectory`. The wrapper uses one reusable `artifacts/build/<Configuration>/incremental` directory and records `outputMode=incremental`; repeat builds do not create another complete bin/obj tree. Each invocation still keeps a small, distinct receipt. An explicit package build uses `outputMode=fresh-package` and a fresh `runs/<buildId>/outputs` tree. Only this mode can produce a package accepted by the package preflight; an incremental output is never used as the package source.

The package directory must be empty or new; the build never deletes an existing stage. One build supplies all the suites above. Build uses one MSBuild node and shares the NuGet cache; do not launch competing restores/builds through multiple agents. Each package comes from a fresh SDK output tree, so unrelated files in an ordinary bin directory cannot be copied into it. Source/input snapshots taken before and after compilation, then again before success, must agree.

The evaluated MSBuild project inputs are checked against the recorded repository input set before and after compilation and before success; the test wrapper also checks them before execution. Repository-local Compile/EmbeddedResource/Content, copied None, additional files, analyzers, project references, explicit reference hints, selected manifest/resource settings and reported imports must be recorded, not silently introduced by Git-ignored state. Generated NuGet imports in the owned SDK output are derived from the locked restore. SDK/package inputs outside the repository remain toolchain/restore inputs; any future custom external source/import needs an explicit provenance design. The guard reports an unrecorded input's kind/project, without collecting ignored payloads.

The latest build receipt is `artifacts/build/<Configuration>/build-receipt.json`; each invocation also preserves its receipt under `runs/<buildId>`. It records source commit, dirty-worktree flag, effective input fingerprint, toolchain, executable hashes, both lock hashes and the complete application **and test output** file inventories. The test output's referenced application copy must match the built application executable. The package manifest carries the same build ID and input identity plus every copied file's length and SHA-256. Package preflight compares those identities and the actual staged bytes with the current build before any runtime launch. The staged output includes application defaults, generated binding redirects, dependencies/resources and third-party notices. The build-inventory regression checks stable identity after JSON serialization and directory enumeration changes.

All suites reuse the current matching build and stage. Do not rebuild between them unless inputs change. Explicit package qualification retains one reconstructible full output per requested package; it does not grow the routine incremental output. At increment closeout, the coordinator reviews each superseded build ID, preserves its receipt, binding configuration, referenced logs/manifests and necessary package evidence, and retires only that named `outputs` directory once no pending check needs its executable paths. Retain the current output for further checks. There is no automatic blanket deletion of evidence, packages or user data. CI retains its single run's uploaded evidence for 14 days and does not upload duplicate bin/obj trees.

Low-level runtime invocation inside Test-Client is the built **net48 test executable**, not an assumed MTP invocation:

```text
MyWHMS.Client.Tests.exe -trait Suite=Unit -xml <absolute-results>/runs/<invocationId>/tests.xml -failSkips -failWarns -noAutoReporters
```

The wrapper requires a build receipt for the current commit, verifies the effective source/harness input fingerprint, evaluated project-local inputs and complete test output identity (including the referenced application, runner configuration and runtime dependencies) before launch; it rechecks the output after execution, creates a unique invocation directory, checks fresh XML counts and propagates process/test errors. A fresh failure receipt exists even when preflight stops execution; prior summaries are preserved separately. Zero discovered tests, skipped/not-run tests and runner errors fail. `-Method <qualified-pattern>` optionally selects focused tests. PackageProbe requires an explicit stage and stores reports outside it. Its subprocess working directory is separate from the executable location, which detects accidental source/bin dependencies.

RunnerQualification is an isolated harness fixture, excluded from the Unit suite. Test-RunnerContract deliberately supplies an incorrect expected parser result to make exactly one fixture fail; then restores the expectation and requires success. It separately runs an unmatched method filter and requires rejection of zero tests. Every child control must have the current invocation/build/input identity, the expected command and fresh completed XML; an earlier expected-failure receipt cannot qualify a preflight failure. These are runner checks, not additional business assertions. Test-LockedRestore copies only build inputs to a temporary fixture, changes the Serilog request without changing locks, requires NU1004 and verifies lockfiles remain untouched. Only the owned temporary fixture is removed. Each invocation has a fresh `runs/<invocationId>/` directory, initial FAIL receipt, source/input/lock identity and a latest receipt that remains FAIL on unsuccessful reruns; previous raw records are preserved.

`Test-EvidenceIntegrity.ps1` qualifies these review remediations on a clean fresh-package build: a changed test runner configuration must fail before execution, restored bytes must run the passing runner fixture, Git-ignored synthetic Compile and EmbeddedResource inputs in a disposable worktree must be rejected, and a successful locked-restore control followed by a deliberate pre-restore failure must preserve the old PASS but publish a new FAIL. The worktree and temporary test-output mutation are owned by the control; no staged application or user state is changed. CI runs this control before the regular native suites. Historical receipts retain their original source identities; these new assertions need their own final-candidate CI evidence.

CI calls these same scripts, publishes bounded evidence and a trial package for 14 days, and reports the stable aggregate check `validate`. Actions are pinned to the actual checked commits of checkout v6, setup-dotnet v5 and upload-artifact v5. Branch protection/required-check configuration is a separate repository setting, not inferred from the check's name. Windows Server CI is useful Framework runtime evidence; it does not qualify Windows 10/11 Designer or desktop interaction.

## Startup and UI boundary

No arguments start the representative foundation window. Exactly `--probe-output <nonempty-path>` selects a noninteractive probe; invalid/unknown/duplicate options return 64. Probe failure returns a nonzero status and must not create a success report. The finite UTF-8 report contains the target identity, actual process architecture/runtime and allowlisted dependency identity/location/file version. It does not read user configuration, call a backend, launch an update or dump environment variables. Report metadata is not proof of visual rendering.

The form uses the pinned Krypton classes, a central manager/palette/font, a scrollable field layout, text/numeric/selection controls and read-only navigation/list examples. CommunityToolkit field-based generated SampleText and ResetSampleTextCommand are connected to actual controls. The sample has no purchasing data, login or save workflow. WF-01 owns reusable docking, full theme/DPI catalogue and workbench behavior.

Use [laptop qualification](../acceptance/WF-00-LAPTOP.md) to record Visual Studio Designer save/reopen, normal startup/close and 100% plus one available higher-DPI condition. Keep other display conditions NOT_VERIFIED.

## Configuration and logs

Precedence: compiled unconfigured defaults -> optional `appsettings.json` beside binaries -> optional `client.settings.json` under `%LOCALAPPDATA%\MyWHMS.WinForms`. No environment or command-line configuration providers exist. The deployment default contains no endpoint or credentials. Example user setting:

```json
{
  "Server": {
    "BaseUrl": "https://whms.example.test/"
  }
}
```

Missing/null URL permits an unconfigured foundation startup. Supplied URLs must be absolute HTTP(S) without embedded user information, query or fragment; blank, wrong-type or malformed values produce a fixed safe source/key error with corrective guidance. Configuration is bounded and is not an authentication/token store. HTTP transport/login policy arrives in WF-02; this increment performs no network requests.

Logs live under the data root's `logs` folder, outside the installation directory (intended `%LOCALAPPDATA%\Programs\MyWHMS.WinForms`). The logging facade accepts only finite event/code enums. No free-form messages, exceptions, configuration dumps, HTTP bodies, cookies or editor models can be passed into it. The native Windows Unit suite recorded in [Windows qualification](../acceptance/evidence/WF-00-CI.md) passes the serialized-file, finite-event-bound, size-rolling and retention assertions. The calculated maximum per rendered event is 103 UTF-8 bytes; the single-file allowance is therefore threshold + 102 bytes. The intended retention scope is one owned sink under a normally writable directory; the disposable native sink fixtures have passed on the recorded Windows Server host; interactive startup remains separately unverified. Locked/undeletable files or concurrent application instances are not claimed as an OS-enforced quota. Production thresholds are 5 MiB and at most 10 files; a rolling sink may finish the final event beyond the threshold, bounded by the documented per-event maximum. Dispose flushes normal exit. No draft, mutation queue, cookie file or cold-start replay is implemented.

## Package provenance and notices

[Dependency notices](../references/DEPENDENCY_NOTICES.md) records all selected and transitive package metadata/licenses. The application carries THIRD-PARTY-NOTICES.txt. Toolkit/Navigator/Ribbon/Workspace package metadata names immutable source `0a92d7e9db4ee43a97b0321462f4c109c60f6cc7`; Docking metadata names a build timestamp rather than a valid commit SHA, so its exact source mapping remains unproven. Binary/package identities are nevertheless pinned by NuGet content hashes. No vendor source patch, Canary/Lite substitution or Extended package was introduced.
