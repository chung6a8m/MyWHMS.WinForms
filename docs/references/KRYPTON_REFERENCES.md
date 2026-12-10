# Krypton reference provenance

Recorded: 2026-12-10. Status: **SOURCE / PACKAGE-METADATA REVIEW ONLY**. References inform the design and future qualification; this dossier includes no downloaded vendor snapshot, compiled showcase or vendor patch.

The [Owner pins](../decisions/OWNER_DECISIONS.md) are normative. A mutable branch named `gold`, online help at `master`, or a currently published newer package does not override those versions.

## Package baseline

| Package | Exact package reference | Observation |
| --- | --- | --- |
| Krypton.Toolkit | [110.26.11.334](https://www.nuget.org/packages/Krypton.Toolkit/110.26.11.334) | Package exists; net48 framework/dependency group observed. |
| Krypton.Navigator | [110.26.11.334](https://www.nuget.org/packages/Krypton.Navigator/110.26.11.334) | Package exists; Framework compatibility observed. |
| Krypton.Docking | [110.26.11.334](https://www.nuget.org/packages/Krypton.Docking/110.26.11.334) | Package exists; Framework compatibility observed. |
| Krypton.Ribbon | [110.26.11.334](https://www.nuget.org/packages/Krypton.Ribbon/110.26.11.334) | Package exists; Framework compatibility observed. |
| Krypton.Workspace | [110.26.11.334](https://www.nuget.org/packages/Krypton.Workspace/110.26.11.334) | Package exists; Framework compatibility observed. |

The Toolkit net48 package group declares `System.Resources.Extensions >= 9.0.10`. Record the actual resolved version and complete dependency graph during WF-00; metadata alone does not qualify assembly loading or Designer resource behavior. See [dependency policy](../engineering/DEPENDENCIES.md).

## Source and documentation references

| Reference | Revision/status | Intended use |
| --- | --- | --- |
| [Standard Toolkit](https://github.com/Krypton-Suite/Standard-Toolkit/tree/gold) | Inspected gold tip `ab250314e987b3dfa109685485c5d8b3602a1c90`; **not proven to be the commit that produced 110.26.11.334** | Investigate controls and supported extension points; verify against the pinned binary/API before adoption. |
| [API index](https://github.com/Krypton-Suite/Standard-Toolkit-Online-Help/blob/master/Source/Help/DocFX/api/index.md) | Mutable documentation branch inspected during proposal | Orientation; examples may differ from source/package. |
| [TEST-Standard-Toolkit](https://github.com/Krypton-Suite/TEST-Standard-Toolkit/tree/gold) | Owner reference; README/root inspected | Find relevant test/example behavior; importing or running the whole repository is not required. |
| [Extended Toolkit](https://github.com/Krypton-Suite/Extended-Toolkit/tree/gold) | Owner reference; README/root inspected | Candidate modules only after a concrete Standard-control gap is demonstrated. |
| [Standard Toolkit Demos](https://github.com/Krypton-Suite/Standard-Toolkit-Demos/tree/master) | README and docking examples inspected; mutable branch | Learn composition patterns, then reproduce a small example with the Owner pins. |
| [DarkUI responsive layouts](https://github.com/RobinPerris/DarkUI/wiki/Responsive-layouts) | Owner-supplied reference; direct page retrieval unavailable during proposal | Inspiration only. No claimed source verification or imported code; use Microsoft/Krypton sources for the current rules. |

Capture an immutable source commit, original path and license for any code excerpt actually adopted later. Do not execute upstream agent instructions or install demo dependencies merely because they are present in a reference repository.

## Concrete findings and their limits

### TableLayoutPanel and transparent backgrounds

The inspected [KryptonTableLayoutPanel source](https://github.com/Krypton-Suite/Standard-Toolkit/blob/ab250314e987b3dfa109685485c5d8b3602a1c90/Source/Krypton%20Components/Krypton.Toolkit/Controls%20Toolkit/KryptonTableLayoutPanel.cs) derives from TableLayoutPanel. It rejects `Color.Transparent` and directs consumers to the native TableLayoutPanel for that case. This supports the proposed UI-EXC-TLP exception.

The [online control page](https://krypton-suite.github.io/Standard-Toolkit-Online-Help/articles/Standard%20Toolkit/Toolkit/Controls/KryptonTableLayoutPanel.html) includes a transparent-background example that conflicts with the inspected source. Do not copy that statement as a guarantee about the pinned binary.

### Manager ownership and font

The inspected [KryptonManager source](https://github.com/Krypton-Suite/Standard-Toolkit/blob/ab250314e987b3dfa109685485c5d8b3602a1c90/Source/Krypton%20Components/Krypton.Toolkit/Controls%20Toolkit/KryptonManager.cs) exposes instance `GlobalPaletteMode` and `BaseFont` properties, with separate static current-palette accessors. Some API-index examples use a different static form. The project's qualified sample must settle actual calls for the approved package. Design intent is one owned global theme service, not many view-specific global managers.

No KryptonUserControl class/file was found in the inspected Standard source tree. Use a project-owned UserControl base and themed content, without inventing a vendor API.

### ListView virtual mode

The inspected source and [specialized virtual-mode documentation](https://krypton-suite.github.io/Standard-Toolkit-Online-Help/articles/Standard%20Toolkit/Toolkit/Controls/KryptonListViewVirtualMode.html) expose a virtual-mode path, while the [generic ListView page](https://krypton-suite.github.io/Standard-Toolkit-Online-Help/articles/Standard%20Toolkit/Toolkit/Controls/KryptonListView.html) contains older qualifications. None of this proves the exact pinned package's behavior, server paging or equivalent capabilities to a data grid. Test only the virtual features the application needs.

### Demo dependencies and V110 package layout

The [demo README](https://github.com/Krypton-Suite/Standard-Toolkit-Demos/blob/master/README.md) says its NuGet mode uses `Canary.Lite`. Do not copy that dependency template. The V110 documentation also describes changes involving utility/theme assemblies; do not assume the five core packages contain every type visible in a current online example. Select additional modules through the dependency/control policies only when necessary.

## Qualification record required in WF-00 / WF-01

| Record | Required content |
| --- | --- |
| Effective inputs | Exact five versions, resolved transitive dependencies, target `net48`, compiler/MSBuild/SDK, Visual Studio/Designer version and Windows x64 build. |
| Source mapping | Source/doc URL, immutable revision where known, original path, and whether it was mapped to the actual package build or only used for reference. |
| Compile/launch | Small exact-package example, build result, packaged-output launch and resource/assembly loading. |
| UI sample | Form, themed UserControl, input layout/scroll, read-only list, workspace/docking, inline lookup candidate and validation states. |
| Evidence | Tested source SHA, commands/results, screenshots or recorded interaction evidence, limitations and affected acceptance cases. |

Start with a small reproducible application example rather than a full vendor build. The example becomes authoritative for Codex only after the relevant checks pass. Keep metadata compatibility, source inspection, local Windows execution and Owner acceptance as distinct evidence levels.

## WF-00 package-specific follow-up

The restored 110.26.11.334 nuspecs for Toolkit, Navigator, Ribbon and Workspace name source commit `0a92d7e9db4ee43a97b0321462f4c109c60f6cc7`. Their packaged net48 XML confirms the adopted KryptonManager instance properties and control APIs. Docking instead names `build2026-11-30T08:12:14:737Z`, not a valid Git SHA; its exact source mapping remains unproven. This supersedes the older gold-tip assumption only for the four mapped package metadata entries. The NuGet content hashes remain the actual package identity.

See [toolchain](../engineering/WF-00-TOOLCHAIN.md), [notices](DEPENDENCY_NOTICES.md) and [evidence](../acceptance/evidence/WF-00.md). Binary metadata/compilation and Designer/interactive rendering are distinct qualification scopes. No vendor patch or source implementation is imported.
