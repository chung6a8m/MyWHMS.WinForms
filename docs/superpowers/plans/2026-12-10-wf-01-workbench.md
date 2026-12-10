# WF-01 Workbench Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task.

**Goal:** Start a Vietnamese desktop workbench with a runnable, isolated catalogue for qualifying the shared UI.

**Architecture:** Keep the existing host and test project. Use a session-only sample store, scoped pages and observable editing models. Only the preference adapter writes the versioned layout projection. Keep the WF-00 Designer form available from the Ribbon.

**Tech Stack:** net48 x64, C# 12, SDK 10.0.116, existing locked packages.

**Spec:** [Approved client design](../specs/2026-12-10-client-design.md), [patterns](../../ui/WORKBENCH_PATTERNS.md), [acceptance](../../acceptance/ACCEPTANCE.md).

## Global Constraints

Use this checkout on codex/wf-01-workbench, no worktree. Krypton 110.26.11.334 first, 96 DPI baseline, Segoe UI 10.5pt, resources in Vietnamese. Keep business state in RAM. No backend, production writes, dependency or harness changes. One coordinator runs builds.

## Review Focus

- Explicit lookup selection, Esc and line identity after reordering.
- Invalid decimal text during save or close.
- Duplicate opens and temporary identity replacement.
- Cancel exit across multiple dirty pages, blocked operations before discard.
- Corrupt preferences, removed monitors and floating panels.

### Task 1: Document catalogue

- [ ] Add DocumentTests under tests/MyWHMS.Client.Tests/Binding for isolated snapshots, stable positive line IDs, selected lookup identity and exact Vietnamese decimal rejection.
- [ ] Add Views/DocumentView.cs, related lookup grid, localized resources and ViewModels/Document*.cs in src/MyWHMS.WinForms. Use a bounded catalogue with in-cell search, explicit add/delete, keyboard commit/cancel and validation focus. Save in RAM only.
- [ ] Exercise Ctrl+S, Enter, Esc, Tab, Shift+Tab and sort/insert/delete on Windows. Distinguish interaction from model evidence.

### Task 2: Workspace and catalogue host

- [ ] Add Binding/WorkspaceTests.cs and a Windows STA smoke test. Assert a real Ribbon and tabs, focus existing records, keep drafts separate, protect dirty and unresolved state and dispose pages.
- [ ] Wire Bootstrap/ClientBootstrapper.cs to Views/ShellForm.cs. Use one Krypton navigator, KryptonDockingManager for navigation and shared active-page commands. Implement ViewModels/Workspace.cs and Views/MasterView.cs for a working-copy editor with long table, cancellable selection and bounded list. Keep master and document samples independent.
- [ ] Verify active commands, scope lifetime, list refresh and an aggregated exit decision. Keep sample saves distinct from server acknowledgement.

### Task 3: Preferences and qualification

- [ ] Add Binding/LayoutTests.cs for invalid/unknown/oversized settings, offscreen geometry and a finite storage schema. Implement Bootstrap/LayoutStore.cs, Views/ClientTheme.cs and shell restore/reset. Test light and dark modes and moving/pinning/floating the registered navigation panel without replacing documents.
- [ ] Run locked Release build, native Unit and PackageProbe using [WF-00 commands](../../engineering/WF-00-TOOLCHAIN.md) with artifacts/WF-01 paths. Check diff, review and record actual identities in [WF-01 evidence](../../acceptance/evidence/WF-01.md). Keep missing DPI/Designer/CI checks open. Revert the feature delta to return to WF-00, leaving user files intact.
