# WF-00 Windows CI qualification

Updated: 2026-12-10 (Asia/Bangkok). This record retains the original independently reconciled native run at `41479f14f1abeef9668de976fbef43cebaa88e5e`, [run 48556096293](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48556096293), attempt 1, PASS 2/2. Final PR remediation and merge identities are recorded in [WF-00 closeout](WF-00.md#closeout--2026-12-10-asiabangkok). WF-00 is merged and **OWNER_ACCEPTED / CLOSED (delivered scope)**; target Windows 10/11 interactive, Designer and DPI qualification remain NOT_VERIFIED. G-FOUNDATION remains OPEN.

## Source and platform identity

| Item | Observed value |
| --- | --- |
| Tested public source | `41479f14f1abeef9668de976fbef43cebaa88e5e`; clean checkout |
| Build ID | `802c876773224e5ba7b9a222e969059b` |
| Effective input fingerprint | `a80ba4b73686f921c62e9d68c8500bde98cf44ee5a9ca4fd6a705b278b1db5d7` |
| Actual host | Windows Server 2022, OS build `10.0.20348`; image `win22` / `20261129.381.1` |
| Native runner | xUnit.net v3 in-process 4.0.4, 64-bit .NET Framework `4.8.9363.0` |
| Framework registry Release | `533509` |
| SDK / MSBuild / compiler | `10.0.116` / `18.0.38.57010` / `5.0.0-2.26569.110 (70751fcf)` |
| PowerShell | `7.6.10` |
| Installed IDE inventory | Visual Studio Enterprise 2022 `17.14.37906.3`; Designer was not opened by this CI |
| Application SHA-256 | `692a975ac4d057c24ca47405ad4d574f7394d4273901232ec16ae49a04ff496a` |
| Test executable SHA-256 | `6f98d2378efc11f9183bc92e632c1456a9fa7e07d886eaf64ed86ad31d486aac`; compared by native test preflight, not separately archived |
| Package | 51 files plus manifest; inventory `b6e16c666184bcfb5dd906cfc9308e28ef07df2b49d4961507ada35babe24fc2` |
| Package manifest SHA-256 | `692be24478ce9b931348432969b5106e7e7ff02b3a4b727b245578d76843228e` |

The process-launch captures also retain `Environment.OSVersion` as `Microsoft Windows NT 6.2.9200.0`. That is the Framework compatibility-reporting value from the test host, not evidence of a second tested operating system. The job provisioning log and PowerShell build receipt identify the actual Server 2022 / build 20348 host.

The [CI evidence manifest](WF-00-ci-manifest.json) preserves exact run, job, artifact, invocation, input, lock and executable identities. All 38 recorded source-input hashes were reconciled against the implementation; all 51 copied package files, both locks, manifest and binding configuration were reconciled with the archived bytes.

## Actual execution results

| Check | Actual result |
| --- | --- |
| Locked restore / Release build / fresh package | PASS; 0 warnings, 0 errors; `net48`, x64, explicit `win-x64`. |
| Inventory round-trip/order control | PASS on the actual 51-file Windows output. |
| Repeated locked restore | PASS; committed locks unchanged. |
| Deliberate dependency change | Expected NU1004 for the isolated Serilog request change; locks unchanged. |
| Unit suite | **59 passed**, 0 failed/errors/skipped/not-run; 13 startup/probe, 1 generated MVVM, 45 configuration/logging cases. |
| Runner failure control | Exactly 1 discovered, executed assertion failure; nonzero runner/wrapper outcome. This is expected negative evidence. |
| Runner restored control | Exactly 1 passed; zero exit. |
| Zero-test control | Exactly 0 discovered; fresh XML exists and the wrapper rejects it. |
| PackageProbe suite | **8 passed**, 0 failed/errors/skipped/not-run. |
| Aggregate `validate` | PASS, requiring the successful Windows job. |

Receipt/XML counts, exact commands, current build/source/input/test hashes and distinct invocation IDs agree. The failure fixture is an actual xUnit assertion failure, not a missing runner or preflight exception. No skipped or unexecuted case is counted as a pass.

The eight PackageProbe tests produce seven process captures:

| Process case | Exit / observation |
| --- | --- |
| Original staged diagnostic | 0; complete finite report. |
| Clone with spaces and synthetic private environment | 0; complete finite report; fixture secret absent. |
| Clone missing required Krypton.Workspace DLL | 1; no success probe report. |
| Missing output / unknown option / duplicate option / blank output | 64 for each of four launches. |

All seven captures completed without timeout or truncation and reported no observed window or synthetic-secret disclosure. The separate manifest/content assertion does not launch a process. The original package remains intact; the copied-package cases use disposable clones and separate working directories. These are diagnostic launches, not interactive WinForms qualification.

The native Unit suite now exercises actual configuration precedence/error handling and serialized Serilog rotation/retention/privacy behavior under its disposable single-owner writable-directory fixtures. The calculated 103-byte event bound remains a calculation; the passing sink assertions do not establish an OS-enforced quota for concurrent processes or undeletable files. Interactive startup/error dialogs still need the laptop observations.

## Failed first run and corrective delta

[Run 48554568454](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48554568454), attempt 1, tested initial public source `db98e5e0167c5d5bb430b4ee66449172ae828e8e`. It failed at locked restore with NU1004, before compilation or native tests. Its artifact `16410530519` has SHA-256 `b427f2b96b49256fade22a31d73c2d78b5fb292fbcb5eeb127be8b3c0e3b8bf8` and contains only the two original lockfiles; it is retained as failure evidence.

The pinned SDK applies two host-dependent defaults: it infers the .NET Framework executable RID only on Windows, and it conditionally injects the umbrella reference-assemblies package according to installed targeting packs. Each mismatch was separately reproduced by one property override on Linux, without changing source locks.

The correction explicitly sets `RuntimeIdentifier=win-x64` and `AutomaticallyUseReferenceAssemblyPackages=false`. Both projects retain the exact direct `Microsoft.NETFramework.ReferenceAssemblies.net48` 1.0.3 reference. NuGet generated the new locks; locked mode was not bypassed for qualification.

The app base graph changed from 48 to 47 entries and tests from 64 to 63 solely by removing the implicit umbrella. Every surviving entry, version, content hash and dependency record is unchanged. The new RID sections contain one app entry and four test entries, selecting Windows managed implementations from packages already present at the same versions/hashes. No new native asset was added by those entries. The local correction at `dfec03bd9bc701296eb0d570a6ee5e3c4eca82b2` passed a clean locked build and the actual Serilog negative control; source/asset review accepted the scoped fix. The public correction `41479f14f1abeef9668de976fbef43cebaa88e5e` has the identical tree `6c49d7f22703c21ecd406c745ff70a3ce4a42faa` and received the successful Windows execution above.

## Publication and evidence provenance

The Owner explicitly authorized public source publication, this PR and Windows CI on 2026-12-10. Git CLI credentials were unavailable, so the authenticated GitHub connector created commits with new metadata. The initial public tree `32d425067d0d7335e7c6becfd31b21f90be6520a` was byte-identical to local HEAD `5eae0852f9095e1fed7b5ca153627954fc7cd42b`; the original local tested SHA `ca614ef813e9d584007f2b7a1189c621228f1903` remains unchanged in its historical receipts. The original publication block is resolved; it is not current status.

[Artifact 16410812261](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48556096293/artifacts/16410812261) contains 7,935,806 bytes / 104 ZIP entries. Its downloaded SHA-256 `ab9d7d5c319d75a90885fd20668056175425b00de5f9b10a07df2f5f83dc797b` matches GitHub's artifact digest, and ZIP integrity was checked. The uploaded trial package is the one actually tested by PackageProbe. GitHub retention expires on 2026-12-24; local raw captures retain the same bytes and identities.

The later documentation update changes only status, evidence manifests, plan tracking and the laptop procedure. Application/test source, resources, dependencies, scripts and CI remain unchanged from `41479f14f1abeef9668de976fbef43cebaa88e5e`. Reused results keep that exact tested SHA; final PR checks remain visible on the PR. Do not reassign the earlier Linux or Windows receipts to the documentation HEAD.

## Remaining qualification

- Windows 10/11 interactive staged startup/close, actual controls/binding/focus/layout and recorded 100% plus one higher display scale.
- Visual Studio 2022 Designer open/save/reopen on the intended laptop.
- Interactive valid/missing/malformed configuration startup observations, with original user settings preserved.
- Owner acceptance and merge authorization were outstanding at the original native run; both are now recorded in the WF-00 closeout.

Use [WF-00 laptop qualification](../WF-00-LAPTOP.md). Reuse the unchanged CI package and native results for compatible observations; rerun affected checks only if inputs change or a concrete local failure requires it. The original run does not establish the later merge or main CI; see the closeout for their separate identities.

## Subsequent native executions and merge

- Prior PR run [48559419407](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48559419407) at `e9c6cd3a83411a28ccc5dc02b5a372cf4fa1a1c7`: PASS 2/2; historical raw reconciliation remains attached to the PR. The subsequent F1–F3 harness changes required new verification.
- [PR CI run 48568193963](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48568193963), at `4014846af2a91925c94accddb179b8f8c2bef72e`: PASS 2/2 after F1–F3; 59 Unit, 8 PackageProbe and regression controls passed per prior log review. [artifact 16415674835](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48568193963/artifacts/16415674835) identity was checked from GitHub metadata, not independently extracted. Preserve the original manifest for the original native run.
- [PR #1](https://github.com/chung6a8m/MyWHMS.WinForms/pull/1) merged at `333732e5116f5b8094c4149298aa79680ffbcba7`, with identical tree to the reviewed candidate. [main push run 48573216167](https://github.com/chung6a8m/MyWHMS.WinForms/actions/runs/48573216167): MAIN_CI_VERIFIED / PASS 2/2 at that separate SHA at closeout observation. See [WF-00 evidence](WF-00.md) for the acceptance and deferred platform coverage.
