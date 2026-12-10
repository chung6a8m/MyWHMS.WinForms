# WF-01A — View binding qualification

Execution base `2ec5facc0d313604d9f40e07239e8cbf273deb32` was refreshed from origin/main. The full delta from planning base `dc89a35b4f6659b6644b4ffc3b3d7a928bc3ddc4` contains only the plan, spec, index and roadmap. WF-01 remains closed in its delivered scope. Its runtime-tested merge `e316f552b3f177e790ff1ef076791e3045c08c14` and CI belong to [WF-01](WF-01.md).

## Pre-run impact

| Cases | Execution | Affected boundary |
| --- | --- | --- |
| WF-BIND-01..03, 05 | Both modes, focused Unit | Actual Krypton controls, raw string properties, command eligibility, errors and UI dispatch |
| WF-BIND-04, 06 | Both modes, focused Unit | Page/handle lifetimes, cancellation, selection, navigation and Ribbon routing |
| WF-BIND-07, 09 | Complete Unit, including ShellTests, ShellDocumentTests and awaited STA tests | Shared shell, clean timeout and the original editor regressions |
| WF-BIND-08 | Exact lock regeneration, locked staged Release build and PackageProbe, plus desktop trial | Selected net48 asset, positive staged type activation and clone-only missing DLL |
| WF-BIND-10 | Reviewed comparison and final retained build, complete Unit, PackageProbe | Project-owned glue, dependency size and adoption surface |

Use the plan's Build-Client and Test-Client commands under `artifacts/WF01A` with distinct stages. Record hosted and manual desktop observations separately. Backend execution is outside this local fixture. Designer, platform gates, CI and Owner acceptance each retain separate status. No prior runtime result is reused as WF-01A execution.

## Execution

WF-BIND-01..10 are NOT_VERIFIED pending execution.

### Package qualification

- The original checkout path produced CS1566 and NETSDK1004 with generated paths. All later commands ran through `W:` mapped to the same checkout.
- Red control: PackageProbe 8/9 at build `83b8d77099784991bf83e39ba77dfd40`, with the new case failing because the candidate report key was absent (`artifacts/WF01A/probe-red-02`).
- First candidate: PackageProbe 8/9 at build `6295a1c0756d40b5a9aa978763079ba1`. Reflection-only loads of the stage and clone conflicted in the test process. The corrected test compares the DLL hash to the test-output assembly and reads the informational version from that assembly.
- Corrected candidate: locked Release build `9e2a8a167e4c499389f3d5e66a5e19e6`, PackageProbe 9/9, zero failures/errors/skips/not-run. All three runs report base SHA `2ec5facc0d313604d9f40e07239e8cbf273deb32` with dirty inputs distinguished by receipt hashes. See `artifacts/WF01A/probe-t1b/runs/27985eb37a274068b77aec25f132833c`.
- Both lockfiles add only KGySoft 10.5.1. The selected `lib/net472` DLL reports assembly version 10.5.0.0, file version 10.5.1.0 and informational version 10.5.1. The staged process instantiated `CommandBindingsCollection`. Removing only the KGySoft DLL from a disposable clone produced a nonzero exit without a success report.

### Adapter and STA harness

- Red compile failed on the missing View binding contract. The initial runtime fixtures uncovered two Ribbon assumptions: the item stores its own Enabled value, while its renderer reads the attached command, and PerformClick requires a hosted Ribbon item. The tests now use an item in the real shell Ribbon and check its attached command and actual dispatch.
- Build `372f81f110554b13b04f240d81ce4e71` at `f330db34c8a5fd3142cb1ba1bc7a51adc560ca30` with dirty inputs. Focused binding 12/12 and ShellTests 3/3, including the awaited exception and live-fixture timeout with observed STA exit. Raw receipts `artifacts/WF01A/bind3/runs/2af571586820495989582d215a58eb14` and `artifacts/WF01A/sta/runs/8311b2f0a0b249c8aafe1c1b002748cb`.
