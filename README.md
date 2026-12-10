# MyWHMS.WinForms

Independent Windows client for [MyWHMS](https://github.com/chung6a8m/MyWHMS), targeting **.NET Framework 4.8**, **Windows 10/11 x64**, and the Owner-pinned **Krypton Suite 110.26.11.334**.

## Current status

WF-00 is merged and **OWNER_ACCEPTED / CLOSED (delivered scope)**; target Windows 10/11 interactive, Designer and DPI qualification remain NOT_VERIFIED. **G-FOUNDATION remains OPEN.** [PR #1](https://github.com/chung6a8m/MyWHMS.WinForms/pull/1) merged at `333732e5116f5b8094c4149298aa79680ffbcba7`. [PR CI run 48568193963](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48568193963) passed both jobs on `4014846af2a91925c94accddb179b8f8c2bef72e` after F1–F3 remediation (59 Unit and 8 PackageProbe passes reported by the execution-log review). [main push run 48573216167](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48573216167): MAIN_CI_VERIFIED / PASS 2/2 at the merge SHA at closeout. See [WF-00 evidence](docs/acceptance/evidence/WF-00.md) for distinct source, execution and acceptance identities. The solution contains the net48 x64 executable, representative Krypton surface, generated MVVM binding, deterministic configuration, bounded logs, locked packages and Windows test/packaging scripts.

WF-01 is **MERGED / OWNER_ACCEPTED / CLOSED (delivered scope)**. [PR #2](https://github.com/chung6a8m/MyWHMS.WinForms/pull/2) merged at `e316f552b3f177e790ff1ef076791e3045c08c14`; [main push run 48588751849](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48588751849) passed 2/2 (88 Unit and 8 PackageProbe) at that merge SHA. G-WORKBENCH, G-EDITOR and G-RECOVERY remain OPEN; outstanding Windows/DPI/IME/Designer/configuration qualification remains NOT_VERIFIED. WF-02 is next and remains planned. WF-01 provides a [runnable workbench catalogue](docs/ui/WF-01-CATALOGUE.md) with controlled docking, a Ribbon, a warehouse working copy and independent sample documents with inline product/unit selection. Only layout and theme preferences persist. Sample saves last until exit. See [WF-01 evidence](docs/acceptance/evidence/WF-01.md) for tested scope. Login, real purchasing and receiving, inventory reconciliation and updates remain later increments.

## Build and run

Use Windows x64, .NET Framework 4.8, the exact **SDK 10.0.116** from global.json and PowerShell 7.2+. The intended Designer is Visual Studio 2022 17.14 with .NET desktop development and the 4.8 Developer Pack. See the [toolchain record](docs/engineering/WF-00-TOOLCHAIN.md) for compiler/runner distinctions and remaining IDE qualification.

```powershell
pwsh -File scripts/build/Build-Client.ps1 -Configuration Release -LockedRestore -PackageDirectory artifacts/WF-01/package
pwsh -File scripts/test/Test-Client.ps1 -Suite Unit -Configuration Release -ResultsDirectory artifacts/WF-01/unit
pwsh -File scripts/test/Test-Client.ps1 -Suite PackageProbe -Configuration Release -PackageDirectory artifacts/WF-01/package -ResultsDirectory artifacts/WF-01/package-probe
& ./artifacts/WF-01/package/MyWHMS.WinForms.exe
```

Use a new/empty package directory. The scripts preserve existing stages and user data. Normal launch opens the Vietnamese sample document list; no backend or credentials are required. For a noninteractive assembly receipt:

```powershell
Start-Process ./artifacts/WF-01/package/MyWHMS.WinForms.exe -ArgumentList '--probe-output', 'probe.txt' -Wait
```

Unit tests exercise the workbench on STA threads with real Krypton controls. They also assert startup argument handling, generated notification/command behavior, configuration errors/precedence and actual log retention/privacy. PackageProbe launches the staged output, verifies metadata and file integrity, rejects invalid arguments and proves a missing required dependency fails in a disposable clone. [Runner/locked-restore controls](docs/engineering/WF-00-TOOLCHAIN.md#build-and-tests) separately prove failure propagation and zero-test rejection. [Laptop qualification](docs/acceptance/WF-00-LAPTOP.md) covers the actual Designer, font/DPI and target-desktop observations.

## Configuration and local state

Deployment appsettings.json is nonsecret and unconfigured. Optional user `client.settings.json` under `%LOCALAPPDATA%\MyWHMS.WinForms` overrides deployment defaults using `Server:BaseUrl`. No environment/command-line provider or backend request is implicit. Invalid supplied configuration produces a safe actionable local error. Logs are bounded and remain in the data root's logs directory outside binaries; they accept only fixed event/code fields. See [configuration/logging details](docs/engineering/WF-00-TOOLCHAIN.md#configuration-and-logs).

## Start here

1. [Documentation index](docs/INDEX.md)
2. [Owner decisions](docs/decisions/OWNER_DECISIONS.md)
3. [Consolidated client design](docs/superpowers/specs/2026-12-10-client-design.md)
4. [Roadmap](docs/roadmap/ROADMAP.md)
5. [Acceptance contract](docs/acceptance/ACCEPTANCE.md)
6. [WF-00 evidence](docs/acceptance/evidence/WF-00.md)
7. [Dependency notices](docs/references/DEPENDENCY_NOTICES.md)

Agents must read [AGENTS.md](AGENTS.md) before implementation.

## Product boundaries

- Native MyWHMS cookie + CSRF authentication through typed HTTP adapters is owned by WF-02.
- Krypton-first controls, centralized theme, 14px-equivalent body font, DPI scaling and TableLayoutPanel input layouts.
- Master-data list-left/detail-right views; independent document tabs with inline grid editing and lookup in their owning increments.
- Controlled docking, layout preferences and reset-to-default in WF-01.
- **Unsaved business data remains in RAM only.** No disk drafts, cookie store, mutation journal or cold-start replay is introduced.
- Per-Windows-account distribution with user-initiated Onova updates is qualified in WF-06.
- Backend remains authoritative for permissions, warehouse scope, inventory, revisions and business transitions.

## Implementation and evidence

Each increment uses an independent PR and impact-based verification. Reused evidence retains its original tested SHA. Source/build, Windows runtime, interactive UI/Designer, CI, merge authorization and Owner acceptance are distinct facts. The current dependency availability probe does not qualify MiniExcel feature output or Onova updates.

The inspected backend design baseline is [`4609ccafcf424718c17a11169769c552f1392ed1`](https://github.com/chung6a8m/MyWHMS/commit/4609ccafcf424718c17a11169769c552f1392ed1). No backend change, connection or production write is included in WF-00. [Source provenance](docs/references/SOURCE_PROVENANCE.md).
