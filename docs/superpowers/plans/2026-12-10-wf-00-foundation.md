# WF-00 Foundation Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Produce a reproducible Windows x64 `net48` executable, qualified dependency graph, actual xUnit execution, Designer/Krypton/MVVM probes, deterministic nonsecret configuration, bounded logging and a packaged startup receipt on which WF-01 can build.

**Architecture:** Start with the real WinForms executable and one test project, plus focused bootstrap/build/test scripts. Add the other projects from the architecture only when a real responsibility is introduced; WF-00 does not need empty feature libraries or a backend connection. Keep diagnostic mode separate from interactive UI startup and free of user credentials/business payloads.

**Tech Stack:** .NET Framework 4.8, Windows x64, SDK-style/PackageReference, five Krypton packages 110.26.11.334, MediatR 12.5.0, the selected compatible library families and xunit.v3.

**Spec:** [Client design](../specs/2026-12-10-client-design.md), [dependency policy](../../engineering/DEPENDENCIES.md), [acceptance](../../acceptance/ACCEPTANCE.md).

## Execution status — 2026-12-10

Implementation for Tasks 1–5 is merged via [PR #1](https://github.com/chung6a8m/MyWHMS.WinForms/pull/1) at `333732e5116f5b8094c4149298aa79680ffbcba7`. WF-00 is merged and **OWNER_ACCEPTED / CLOSED (delivered scope)**; target Windows 10/11 interactive, Designer and DPI qualification remain NOT_VERIFIED. G-FOUNDATION remains OPEN. [WF-00 evidence](../../acceptance/evidence/WF-00.md) records historical local/native runs, final remediation CI and Owner acceptance. [main push run 48573216167](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48573216167): MAIN_CI_VERIFIED / PASS 2/2 at closeout observation.

Checked steps below are complete only in their stated scope. Compound steps requiring outstanding interactive Windows/Designer observations remain unchecked even when their implementation is present. The pre-implementation Windows RED run was not possible and is recorded as a historical limitation, not a pending claim that can be reconstructed later.

## Global Constraints

- Application target `net48`; Windows 10/11 x64; record exact actually tested OS/toolchain.
- `Krypton.Toolkit`, `Krypton.Navigator`, `Krypton.Docking`, `Krypton.Ribbon`, `Krypton.Workspace`: exactly `110.26.11.334`.
- MediatR exactly `12.5.0`; FluentValidation compatible 11.x; no floating package, language or SDK pins.
- Body font 14 logical px at 96 DPI = 10.5pt; proposed Segoe UI; Form/UserControl use DPI scaling; input layout uses TableLayoutPanel pattern.
- No backend runtime/SQL/auth writes are needed for WF-00; no JWT, persistent drafts, hidden journal or disk cookie store.
- Package/version candidates are research inputs; combined compatibility is NOT_VERIFIED until execution.
- Keep project text in the repository's encoding/line-ending convention. Avoid broad artifacts/historical builds.
- This plan began as planned interfaces. Current implementation and actual executed identities are recorded in the evidence document above; unchecked platform observations must not be inferred from the presence of their scripts.

## Review Focus

- Malformed diagnostic arguments must fail without opening a blocking window or falsely reporting probe success; Task 2 tests this.
- A copied installation missing a required assembly must fail the package probe; Task 4 tests this in a disposable directory.
- A build/runner success with zero discovered tests must not count as testing; Task 1 proves failing/passing discovery and Task 5 checks receipts.
- A Designer-created view must preserve the chosen font/DPI and use the actual pinned control APIs; Task 2 records interactive evidence rather than inferring it from compilation.
- Diagnostic/configuration errors must not emit passwords, cookie values or arbitrary environment/config contents; Task 2 tests a sentinel and an explicit output allowlist.
- Configuration precedence, invalid endpoint handling and actual log rotation/redaction must work outside the binary directory; Task 3 owns WF-BASE-07.
- Merely referencing CommunityToolkit.Mvvm does not prove generator compatibility; Task 2 compiles and exercises generated property/command members through the representative view and a binding behavior test.

---

## Proposed file ownership

| Path | Responsibility |
| --- | --- |
| `MyWHMS.WinForms.sln` | Visual Studio solution for implemented projects. |
| `Directory.Build.props` | Actual common compiler/build policy after qualification. |
| `Directory.Packages.props` and project lockfiles | Exact selected dependency graph. |
| `global.json` (when the qualified workflow uses it) | Exact SDK selection; accompany with recorded MSBuild/compiler version. |
| `src/MyWHMS.WinForms/MyWHMS.WinForms.csproj` | net48 x64 executable and owned package references. |
| `src/MyWHMS.WinForms/Program.cs` | STA entry point and diagnostic/UI startup routing. |
| `src/MyWHMS.WinForms/Bootstrap/StartupOptions.cs` | Small command-line contract, no network or configuration dump. |
| `src/MyWHMS.WinForms/Bootstrap/DependencyProbe.cs` | Allowlisted build/runtime/assembly metadata report. |
| `src/MyWHMS.WinForms/Bootstrap/ClientBootstrapper.cs` | Minimal composition root and disposal. |
| `src/MyWHMS.WinForms/Bootstrap/ClientConfiguration.cs` | Explicit configuration sources, typed options and endpoint validation. |
| `src/MyWHMS.WinForms/Bootstrap/ClientLogging.cs` | Allowlisted Serilog events and bounded per-user rolling files. |
| `src/MyWHMS.WinForms/appsettings.json` | Nonsecret deployment defaults only. |
| `src/MyWHMS.WinForms/ViewModels/FoundationPreviewViewModel.cs` | Small real binding surface exercising the chosen MVVM generator syntax. |
| `src/MyWHMS.WinForms/Views/WorkbenchForm.cs`, `.Designer.cs`, `.resx` | Representative Krypton shell/controls, no pretend business workflow. |
| `src/MyWHMS.WinForms/App.config`, `app.manifest` | .NET Framework DPI/compatibility/resource binding configuration. |
| `tests/MyWHMS.Client.Tests/MyWHMS.Client.Tests.csproj` | net48 xUnit v3 test project with a coherent documented runner. |
| `tests/MyWHMS.Client.Tests/Bootstrap/StartupOptionsTests.cs` | Argument and diagnostic-output behavior. |
| `tests/MyWHMS.Client.Tests/Bootstrap/ConfigurationLoggingTests.cs` | Source precedence, invalid configuration, log privacy and bounded retention. |
| `tests/MyWHMS.Client.Tests/Binding/FoundationPreviewViewModelTests.cs` | Generated notification and command behavior used by the view. |
| `tests/MyWHMS.Client.Tests/Packaging/PackageProbeTests.cs` | Actual copied output probe and a missing-dependency negative control. |
| `scripts/build/Build-Client.ps1` | Reproducible build/package stage entry. |
| `scripts/test/Test-Client.ps1` | Selected runner/test suite wrapper with failure propagation. |
| `.github/workflows/ci.yml` | Actual qualified Windows build/test workflow, introduced with source. |
| `docs/engineering/WF-00-TOOLCHAIN.md` | Selected exact inputs, commands, limits and source/Designer observations. |
| `docs/acceptance/evidence/WF-00.md` | Candidate/tested identities and real receipts. |

## Task 1: Reproducible build and actual test discovery

**Files:** solution, build/package props and lockfiles, main/test csproj, build/test scripts, toolchain record.

**Interfaces:**
- Consumes Owner pins and [dependency policy](../../engineering/DEPENDENCIES.md).
- Produces `Build-Client.ps1 -Configuration <Debug|Release> [-LockedRestore] [-PackageDirectory <path>]`.
- Produces `Test-Client.ps1 -Suite <Unit|PackageProbe> -Configuration <Debug|Release> -ResultsDirectory <path> [-PackageDirectory <path>]`.
- Build/test wrappers return a nonzero exit code on restore, build, discovery or execution failure. `Unit` excludes packaging/UI cases; `PackageProbe` requires the explicitly staged disposable package path.

- [ ] Inspect installed Windows/Visual Studio/MSBuild/SDK/Developer Pack and candidate package metadata. Choose one concrete compatible toolchain/runner and record exact inputs in `WF-00-TOOLCHAIN.md`; no guessed backend SDK inheritance.
- [x] Create the executable/test projects with the exact Owner pins and qualified non-Owner patches. Keep Foundation references purposeful: required suite assets must be packaged/probed; feature code is deferred.
- [ ] Select the documented xUnit v3 runner mode and the matching VS/CLI integration. Add the minimal argument behavior test described in Task 2 as an initially failing test; run it with the wrapper and record discovered count plus nonzero result.
- [x] Generate the actual lockfiles, then implement locked restore and build through `Build-Client.ps1`. Build redirects and copy required resources/dependencies to the output. Do not hand-edit a lockfile to suppress a resolution conflict.
- [x] Run `pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore`; expect exit 0 and an actual net48 x64 executable. Repeat locked restore without dependency changes; unexpected graph changes fail.
- [x] Record the actual low-level runner command selected inside `Test-Client.ps1`, exact versions and report format. A wrapper that discovers zero tests fails; keep unsupported interactive UI evidence separate.
- [ ] Commit the reproducible foundation inputs with a focused message, preserving actual failed/passed test evidence for the behavior being introduced.

## Task 2: Target-correct startup, diagnostics and representative Designer surface

**Files:** Program, startup Bootstrap classes, FoundationPreviewViewModel, WorkbenchForm/designer/resx, App.config/manifest, startup and binding tests.

**Interfaces:**
- `StartupOptions.Parse(string[] args)` returns an immutable `StartupOptions` with `string ProbeOutputPath` (null for interactive mode). No arguments select interactive mode; exactly `--probe-output <nonempty-path>` selects diagnostic mode; all unknown/duplicate/missing arguments throw `ArgumentException`.
- `DependencyProbe.Write(string outputPath)` writes an allowlisted UTF-8 text report and propagates failures. Report includes target-framework identity, actual process architecture, runtime version and the loaded identity/location/file version of the five required Krypton assemblies. Assembly version need not equal NuGet package version; compare NuGet identity through the lockfile separately.
- `ClientBootstrapper` owns the service provider and UI lifetime; disposal follows application exit. `Program` returns 0 for completed success, 64 for invalid arguments and nonzero for startup/probe failure.
- The probe mode loads the required assemblies without login/network access and exits; it does not claim that a window was visually tested.
- `FoundationPreviewViewModel` uses the qualified field-based `[ObservableProperty]` and `[RelayCommand]` syntax to expose `SampleText` and `ResetSampleTextCommand`. The representative textbox edits that value and the reset button clears it through the command; no business use case is implied.

- [x] Add tests `Parse_NoArguments_SelectsInteractive`, `Parse_ProbePath_SelectsDiagnostic`, `Parse_MissingOrUnknownOption_Rejects`, `Probe_ReportsRequiredIdentities` and `Probe_DoesNotDumpConfigurationOrEnvironment`. The last test injects a sentinel via a test process environment/config and asserts that it never appears in the report; assert only the explicit metadata keys.
- [ ] Run the Unit suite; verify the newly specified behaviors fail before implementation. Do not add arithmetic/self-mirroring tests merely to inflate the discovery count.
- [x] Implement the narrow parser/probe and startup dispatch. Configure the .NET Framework DPI pattern, call visual-style initialization before creating controls, and use a manager instance for palette/base-font ownership according to the pinned API.
- [x] Add the representative generated ViewModel and one behavior test that subscribes through `INotifyPropertyChanged`, edits `SampleText`, executes `ResetSampleTextCommand` through `ICommand`, and observes the reset notification/value. Build must resolve the generated members using the selected compiler; a package reference alone does not satisfy WF-BASE-05.
- [x] Create a minimal representative KryptonForm with an input TableLayoutPanel pattern, standard text/numeric/selection controls, a themed read-only list and navigation surface. This verifies real assets; the full reusable catalogue/docking/editor behavior belongs to WF-01.
- [x] Run `pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -ResultsDirectory artifacts/WF-00/unit`; expect discovered tests and all specified assertions passing.
- [ ] Run the executable interactively on a qualified Windows desktop; record startup/close, selected palette, body font, 100% and one available higher-DPI display condition. Open/save/reopen the representative view in the intended Visual Studio Designer and record whether it remains usable. Do not claim the entire 100/125/150/200 or mixed-monitor matrix from this limited check.
- [x] Commit startup and representative view with the qualified API observations; record any unavailable interactive step as NOT_VERIFIED with its concrete boundary.

## Task 3: Deterministic configuration and bounded logging

**Files:** ClientConfiguration, ClientLogging, nonsecret appsettings.json, composition/startup integration, ConfigurationLoggingTests and toolchain/evidence records.

**Interfaces:**
- `ClientConfiguration.Load(installationDirectory, userDataDirectory)` loads a typed, validated configuration from explicit locations. Precedence, lowest to highest: compiled safe defaults, packaged `appsettings.json`, per-user `client.settings.json`. Missing optional files are allowed; malformed files report their source and field without echoing raw contents. No implicit environment or command-line provider overrides are added.
- The production per-user data root is `%LOCALAPPDATA%\MyWHMS.WinForms`, separate from `%LOCALAPPDATA%\Programs\MyWHMS.WinForms` binaries. Tests pass a disposable data root. A missing server URL means unconfigured startup; a supplied invalid absolute HTTP(S) URL or URL containing credentials is rejected with an actionable field error before any network attempt. WF-02 owns connection/login UI and transport policy.
- `ClientLogging` creates a Serilog logger with an explicit event/property allowlist and a file sink under the data root's `logs` directory. Engineering defaults: roll at 5 MiB, retain at most 10 files, bound each rendered event, and flush/dispose on normal exit. Record the actual sink version and measured bound, including any permitted single-event overhead. Never destructure arbitrary configuration, HTTP headers/bodies, credentials or editor models.
- Startup/configuration failures return a safe diagnostic or show a local actionable error in interactive mode. No network call, cookie persistence, draft serialization or account provisioning is needed to implement this task.

- [x] Add behavior cases for source precedence, missing optional configuration, malformed JSON and invalid endpoint values. Assert the reported file/key and useful corrective action, with secret sentinels absent from error output.
- [x] Add log-sink cases using a small test rotation threshold: assert that files are outside the supplied binary directory, older files are removed within the configured count/bound, and credential/cookie/token/business-body sentinels never appear in emitted logs. Use representative safe application events and actual serialized output.
- [ ] Run the newly specified cases before implementation and retain meaningful failing evidence; implement the typed configuration boundary, startup handling and allowlisted rolling logger.
- [ ] Wire composition/disposal and run the Unit suite. Launch the built executable against disposable valid, missing and malformed per-user configuration fixtures; record clear startup outcomes without backend access. Task 4 then verifies the staged package. The package probe remains independent of user configuration and uses only its explicit report output path.
- [x] Record actual effective configuration order, data/log locations, sink version, rotation settings and observed privacy/retention results against WF-BASE-07. Commit this behavior without adding user state to the repository or installation package.

## Task 4: Packaged output and a meaningful negative control

**Files:** package staging in Build-Client, PackageProbeTests, Test-Client PackageProbe path, toolchain/evidence records.

**Interfaces:**
- Build package staging copies a coherent output into the explicitly requested directory. It must not place user settings, log data or draft files into that package.
- `PackageProbe` launches `<PackageDirectory>/MyWHMS.WinForms.exe --probe-output <ResultsDirectory>/probe.txt` with a timeout and checks exit/report identity; it operates on the staged package, not `bin` via an accidental working-directory dependency.
- Missing-dependency negative control clones that disposable stage, removes one required Krypton dependency from the clone and checks failure. Never mutate the installation or the original stage.

- [ ] Add failing packaging assertions: coherent stage starts/probes; missing required dependency fails; package excludes secrets/user-state files; actual process is x64 and target remains net48.
- [x] Implement staging and probe invocation with timeout, stdout/stderr/exit capture and no secret/environment dump. Clean only the known disposable clone after preserving needed evidence; never run broad disk cleanup.
- [x] Run `pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory artifacts/WF-00/package`.
- [x] Run `pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory artifacts/WF-00/package -ResultsDirectory artifacts/WF-00/package-probe`; expect a successful original package and an explicitly failed negative-control launch, interpreted as a passing detection assertion.
- [ ] Launch the staged package on the intended Windows desktop outside Visual Studio and verify resource/UI startup. Capture actual identities; do not count diagnostics-only startup as UI verification.
- [x] Commit the staging/probe behavior and record actual dependency/resource findings.

## Task 5: CI entry and honest foundation closeout

**Files:** actual Windows workflow, WF-00 toolchain/evidence record, README status/roadmap links where applicable.

**Interfaces:**
- CI calls the same `Build-Client.ps1` and `Test-Client.ps1` entry points with the selected toolchain.
- Evidence records candidate SHA, each tested SHA, dependency lock and OS/runner identity, actual commands and report paths. CI Windows Server execution is not labelled Windows 10/11 interactive UI evidence.

- [x] Add an available Windows runner/toolchain combination that reproduces the locked build and selected noninteractive tests. Pin/review the action versions; record the image/toolset actually used rather than inferring parity from a runner label.
- [x] Run build, Unit and PackageProbe once on the candidate where the environment permits; upload bounded reports and an artifact manifest. Let real failures propagate; no success-only fallback or zero-test PASS.
- [x] Review the final delta and affected evidence. Reuse earlier receipts only with their original tested SHA and a bounded full-delta justification; inspect dependency, resource, source-generator and harness effects.
- [x] Populate `docs/acceptance/evidence/WF-00.md` against WF-BASE cases with actual facts. Keep Designer/interactive Windows, CI and Owner acceptance distinct. Do not set gates PASS solely because this plan was followed or source compiled.
- [x] Update docs/status and commit. Open the independent WF-00 PR with the implemented output, tested identities, remaining limits and next WF-01 scope; merge only with applicable authorization/checks.

## Plan self-review and execution boundary

The five tasks cover dependency/toolchain selection, executable/runner behavior, target-correct UI/Designer/MVVM probing, configuration/logging, staged-package failure detection and reproducible CI/evidence. Every Review Focus item has an owning task/assertion. Task 2's argument test can bootstrap Task 1's discovery demonstration; implement its assertions once, not twice.

The original plan-only baseline has been implemented, merged and accepted for the delivered WF-00 scope. The execution status above and the linked evidence record identify actual commands, results and source revisions. Native Windows CI qualification is recorded; Designer/desktop observations remain outstanding; a later documentation commit does not turn those missing observations into PASS.
