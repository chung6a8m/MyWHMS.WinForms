# MyWHMS.WinForms

Independent Windows client for [MyWHMS](https://github.com/chung6a8m/MyWHMS), targeting **.NET Framework 4.8**, **Windows 10/11 x64**, and the Owner-pinned **Krypton Suite 110.26.11.334**.

## Current status

**Design baseline recorded on 2026-12-10. Application implementation has not started.** This repository currently contains Owner decisions, architecture, UI contracts, roadmap, acceptance definitions and Codex instructions. No application build, UI, backend-integration or updater PASS is claimed.

The first usable flow is: sign in -> required purchasing master data -> multiple purchase orders -> purchase receipt -> inventory inquiry/reconciliation. The long-term target covers the backend's business and administration functions.

## Start here

1. [Documentation index](docs/INDEX.md)
2. [Owner decisions](docs/decisions/OWNER_DECISIONS.md)
3. [Consolidated client design](docs/superpowers/specs/2026-12-10-client-design.md)
4. [Roadmap](docs/roadmap/ROADMAP.md)
5. [Acceptance contract](docs/acceptance/ACCEPTANCE.md)
6. [WF-00 implementation plan](docs/superpowers/plans/2026-12-10-wf-00-foundation.md)

Agents must read [AGENTS.md](AGENTS.md) before implementation.

## Product boundaries

- Reuse native MyWHMS cookie + CSRF authentication through typed HTTP adapters.
- Krypton-first controls, centralized theme, 14px-equivalent default body font, DPI scaling and TableLayoutPanel input layouts.
- Master-data list-left/detail-right views; independent document tabs with inline grid editing and lookup.
- Controlled docking, per-user layout preferences and reset-to-default.
- **Unsaved business data remains in RAM only.** Closing/crashing the process does not restore unsaved drafts on restart. Close/update prompts protect work during the live session.
- Per-Windows-account distribution with user-initiated Onova updates.
- Backend remains authoritative for permissions, warehouse scope, inventory, revisions and business transitions.

## Implementation and evidence

Future increments use independent PRs and impact-based verification. Reused evidence retains its original tested SHA; new client behavior requires its own evidence. Documentation completion is separate from runtime qualification and Owner acceptance.

The inspected backend source baseline is [`4609ccafcf424718c17a11169769c552f1392ed1`](https://github.com/chung6a8m/MyWHMS/commit/4609ccafcf424718c17a11169769c552f1392ed1). See [source provenance](docs/references/SOURCE_PROVENANCE.md) for reference versions and limits. No backend changes are included in this design commit.
