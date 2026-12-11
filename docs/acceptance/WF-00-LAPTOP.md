# WF-00 laptop qualification — Windows x64

This procedure completes the deferred platform observations that noninteractive Windows Server CI cannot provide. WF-00 delivered scope is merged and Owner accepted, but G-FOUNDATION remains open; this procedure records actual remaining observations rather than granting acceptance. Record the exact client checkout and package identity; preserve original tested SHAs if later changes are documentation-only.

For the current Designer resource defect, use the approved [WF-DESIGN-01 procedure](WF-DESIGN-01-LAPTOP.md) and its implementation candidate. It supersedes the generic Designer step below for that follow-up, requires two dirty saves and post-save verification, and preserves the [historical WF-05 failure](evidence/WF-05.md#designer-observation). The remaining WF-00 platform observations retain their existing scope and evidence identities.

## Preparation

Use [PR #1](https://github.com/chung6a8m/MyWHMS.WinForms/pull/1) and the exact source/package identity in [Windows CI evidence](evidence/WF-00-CI.md). For the staged UI trial, Windows 10/11 x64 and .NET Framework 4.8 are the runtime prerequisites. For source/Designer checks, use the merged implementation revision or exact final CI source recorded in [WF-00 closeout](evidence/WF-00.md) (record any subsequent documentation or other delta explicitly), the SDK from global.json, Visual Studio 2022 17.14 with .NET desktop development / .NET Framework 4.8 Developer Pack, and PowerShell 7.2+. Record Windows edition/build, VS full version, SDK/compiler, Framework release, monitor scale and palette. No backend or credentials are needed.

Prefer the unchanged CI trial package for staged UI/DPI observations, keeping its original package manifest and tested source SHA. This reuses the already passing native suites; it does not require a full Unit/PackageProbe/runner rerun for unchanged inputs. For a fresh source build or a concrete issue, use the affected [build/test commands](../engineering/WF-00-TOOLCHAIN.md#build-and-tests) and a new stage such as `artifacts/WF-00/laptop-package`. Retain manifests and capture `git rev-parse HEAD`. A dirty checkout must describe its delta. Designer save/reopen still requires the source checkout and its actual build; record that identity separately from a reused CI package.

## Native desktop observations

1. Start the **staged** MyWHMS.WinForms.exe outside Visual Studio. Confirm the Vietnamese foundation surface opens without login/network access and closes normally. Record the executable SHA-256, package source SHA and OS build.
2. Enter text in the sample field, move focus, then use Reset. Confirm the visible value clears and focus/layout remains usable. This is a sample ViewModel binding, not a business save operation.
3. Inspect text, numeric and selection controls, read-only list and navigation surface. Confirm the manager's default palette is readable, 10.5pt Segoe UI body text (14 logical px at 96 DPI), keyboard Tab order and the scrollable layout at the minimum window size.
4. Perform the observations at 100% and one available higher Windows display scale. Record exact scale and window condition; do not infer 125/150/200% or mixed-monitor PASS from another condition.
5. Open MyWHMS.WinForms.sln in Visual Studio 2022. Open WorkbenchForm in Designer, select representative Krypton controls, save a harmless layout edit in a disposable branch, close and reopen Designer, then inspect the generated diff. Confirm AutoScaleMode.Dpi, 96-DPI baseline, resources and centralized font ownership remain usable. Do not commit unreviewed Designer changes solely to manufacture evidence.

## Configuration/startup fixtures

The production data path is `%LOCALAPPDATA%\MyWHMS.WinForms`. If it already exists, preserve it; use a temporary Windows user/profile or explicitly back up and restore only the configuration file you change. Never remove unrelated logs/settings or trial data.

- With no client.settings.json, launch/close the staged app: unconfigured startup remains usable.
- With a valid nonsecret Server:BaseUrl, launch/close without making a backend call.
- With malformed JSON and then an invalid URL, verify a local actionable error identifying client.settings.json / Server:BaseUrl, no echoed fixture secret, and no blocking/background network retry.
- Restore the original configuration after the trial. Confirm logs are under the data directory, not the package, and contain finite event/code records only.

The automated Unit suite provides disposable directory tests for these cases. The above process observations establish actual interactive startup behavior without reclassifying CI as laptop evidence.

## Receipt

Create an evidence archive containing source SHA/working-tree status, OS/VS/SDK/Framework details, package manifest, build/test receipts, screenshots or short observations with exact DPI/palette, Designer diff and a result table for WF-BASE-03, Designer portion of WF-BASE-05, applicable representative WF-UI checks and startup fixtures. Redact machine/account details where unnecessary; include no credentials, cookies or business payloads.

Use PASS / FAIL / NOT_VERIFIED per observed case. Keep unsupported scales/OS versions and full WF-01 behavior unverified. Attach the archive to the review handoff; the reviewed candidate and explicit Owner acceptance remain separate records.
