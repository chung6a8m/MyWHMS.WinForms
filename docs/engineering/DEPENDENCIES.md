# Dependency and toolchain policy

Status: the WF-00 implementation selects the exact candidates below and commits actual central versions/lockfiles. See [toolchain](WF-00-TOOLCHAIN.md) and [evidence](../acceptance/evidence/WF-00.md) for combined restore/build/runtime/runner results and remaining Designer qualification. Read [Owner decisions](../decisions/OWNER_DECISIONS.md) before choosing a version.

## Owner-pinned packages

| Package | Exact version | Policy |
| --- | --- | --- |
| Krypton.Toolkit | 110.26.11.334 | Required; no floating range or alternate channel. |
| Krypton.Navigator | 110.26.11.334 | Required, same baseline tuple. |
| Krypton.Docking | 110.26.11.334 | Required, same baseline tuple. |
| Krypton.Ribbon | 110.26.11.334 | Required, same baseline tuple. |
| Krypton.Workspace | 110.26.11.334 | Required, same baseline tuple. |
| MediatR | 12.5.0 | Required; do not auto-upgrade major or add the obsolete DI-extension package. |

NuGet lists compatible .NET Framework assets for the five Krypton packages. The Toolkit net48 dependency group requires `System.Resources.Extensions >= 9.0.10`. Resolve and lock its actual version and all transitive dependencies; do not reinterpret a package minimum as an exact tested application pin. The 110.26.11.334 tuple remains binding even if newer V110 packages exist.

Sources: [Toolkit](https://www.nuget.org/packages/Krypton.Toolkit/110.26.11.334), [Navigator](https://www.nuget.org/packages/Krypton.Navigator/110.26.11.334), [Docking](https://www.nuget.org/packages/Krypton.Docking/110.26.11.334), [Ribbon](https://www.nuget.org/packages/Krypton.Ribbon/110.26.11.334), [Workspace](https://www.nuget.org/packages/Krypton.Workspace/110.26.11.334), [MediatR](https://www.nuget.org/packages/MediatR/12.5.0).

## Non-Owner version candidates

The following versions were observed during the design research. They are candidates for WF-00, **not an approved lockfile or a claim that this combination was executed**. Choose compatible patches, record the reasons and actual resolved graph, and retain selected library families. No additional Owner vote is required for a routine compatible patch selection.

| Family | Observed candidate | Relevant asset/constraint | Qualification focus |
| --- | --- | --- | --- |
| CommunityToolkit.Mvvm | 8.4.2 | netstandard2.0 | Source generators with selected Roslyn/VS; start with supported field-based ObservableProperty or explicit properties rather than assuming newest partial-property syntax. |
| FluentValidation | 11.12.0 | netstandard2.0; **keep 11.x** | Validation/error mapping; avoid duplicate rule systems. Version 12 requires .NET 8. |
| Microsoft.Extensions.DependencyInjection | 10.0.16 | net462/netstandard2.0 | Compatible abstractions, explicit scopes and packaged resource loading. |
| Microsoft.Extensions.Configuration | 10.0.16 | net462/netstandard2.0 | Add only needed Json/Binder providers and pin them coherently. |
| Serilog | 4.4.2 | net462/netstandard2.0 | Select/pin sinks separately; bounded redacted file logging. |
| MiniExcel | 2.0.1 | netstandard2.0 | V2 API family and transitive BCL dependencies; actual Excel round-trip and packaging. |
| Onova | 2.6.13 | net462/netstandard2.0 | Windows packaging/updater integration; no assumption it supplies an installer or app-specific trust/rollback policy. |
| xunit.v3 | 4.0.4 | net472 | Package family is v3 even when package major differs. Select runner mode and VS adapter coherently; generic package may select an MTP variant. |

Primary metadata: [MVVM](https://www.nuget.org/packages/CommunityToolkit.Mvvm/8.4.2), [FluentValidation](https://www.nuget.org/packages/FluentValidation/11.12.0), [DI](https://www.nuget.org/packages/Microsoft.Extensions.DependencyInjection/10.0.16), [Configuration](https://www.nuget.org/packages/Microsoft.Extensions.Configuration/10.0.16), [Serilog](https://www.nuget.org/packages/Serilog/4.4.2), [MiniExcel](https://www.nuget.org/packages/MiniExcel/2.0.1), [Onova](https://www.nuget.org/packages/Onova/2.6.13), [xunit.v3](https://www.nuget.org/packages/xunit.v3/4.0.4), [FluentValidation 12 upgrade guide](https://docs.fluentvalidation.net/en/latest/upgrading-to-12.html).

MiniExcel 2.0.1's netstandard2.0 group introduces `Microsoft.Bcl.AsyncInterfaces`/`Microsoft.Bcl.Memory` dependencies. MediatR and other libraries may resolve to newer compatible BCL assemblies than their minimums. A coherent graph can contain different major numbers; do not force every Microsoft-named package to a single major or manually delete transitive assemblies. Investigate restore/runtime conflicts using the actual lockfile.

## Windows build and designer qualification

WF-00 must record exact Windows build, architecture, Visual Studio/MSBuild, compiler, SDK/resolver, .NET Framework 4.8 Developer Pack and test runner. Runtime target and compiler are separate choices. The backend's .NET 10 SDK is not automatically the right Visual Studio 2022 client toolchain. Choose a supported combination that actually opens the client and its representative views in the intended Designer.

Use SDK-style projects and PackageReference. Central package versions and committed lockfiles must describe the selected graph; CI restores in locked mode after initial lock generation. A `global.json` should be added only after its exact SDK is qualified with the chosen workflow. If the build uses Visual Studio MSBuild, also record that executable/toolset; `global.json` alone does not pin every build input.

Generate the necessary .NET Framework binding redirects for executable/test outputs and inspect/run the packaged output. Verify resource loading, missing-assembly behavior and Designer construction. Do not use unsupported runtime API calls such as modern WinForms bootstrap helpers solely because they appear in a recent sample. Configure high DPI using the .NET Framework pattern. [Microsoft high-DPI documentation](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/high-dpi-support-in-windows-forms) · [binding redirection](https://learn.microsoft.com/en-us/dotnet/framework/configure-apps/how-to-enable-and-disable-automatic-binding-redirection).

Choose one documented xUnit v3 runner mode for the foundation, prove discovery and a deliberately failing/passing behavior on Windows net48, and expose it through the planned test script. Do not assume an arbitrary `dotnet test`, MTP or VSTest command works across unqualified package combinations.

## Sources, licenses and upgrades

NuGet is the runtime dependency source; upstream repositories are read-only implementation references. Record package hashes/lock resolution, exact tags/commits used for code examples, license expressions and notices. MediatR 12.5.0 must be evaluated at its own [tagged project](https://github.com/LuckyPennySoftware/MediatR/blob/v12.5.0/src/MediatR/MediatR.csproj) and [license](https://github.com/LuckyPennySoftware/MediatR/blob/v12.5.0/LICENSE), not by applying a newer major's policy backwards.

Do not add `Extended.Ultimate`, a vendor fork, a second UI framework, an embedded browser, a PDF engine or a new persistence database without a concrete workflow need and recorded impact. New dependencies must fit net48, the Windows target, theme/DPI, deployment, license obligations and resource constraints. An ordinary adapter/composition is preferred to modifying upstream code.

Upgrade in a scoped change: describe motivation and API/asset/license delta; update the full affected pin/lock graph; verify selected runtime, Designer, theme/DPI, editor and packaging cases; retain actual source/tested SHA identities. An upstream `gold` or `master` branch tip is not an exact NuGet source mapping unless independently established. [Krypton references](../references/KRYPTON_REFERENCES.md).

## WF-00 implementation record

WF-00 now includes Directory.Packages.props, both generated lockfiles, the executable/test projects and exact SDK 10.0.116 global.json. xunit.v3.mtp-off 4.0.4 deliberately chooses the native xUnit v3 executable runner rather than the generic package's MTP-v2 default. Additional selected providers, sink and resource/JSON references are recorded in the toolchain document. Package attribution is in [dependency notices](../references/DEPENDENCY_NOTICES.md). Actual execution and Designer status remain separate.
