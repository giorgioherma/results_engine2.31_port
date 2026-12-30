# GCO — Native Engine Research

Shared research repository for G's Cyberpunk2077 Optimizer.

## Navigation

| Location | Responsibility |
|---|---|
| `AGENTS.md` | Permanent agent operating instructions |
| `CURRENT-TASK.md` | Active assignment, scope, plan and acceptance criteria |
| `PROGRESS.md` | Append-only execution history and agent handover |
| `manifests/` | Research input identities and hashes |
| `knowledge/` | Persistent, reusable engine knowledge |
| `investigations/` | Target-specific research and evidence |
| `infrastructure/` | Research architecture, tooling and usage documentation |
| `validation/` | Validation procedures and results |

## Local workspace

The Git repository root is `F-myLIFE/`. Paths below are relative to this README in `results/`. The three read-only input directories are excluded by the root `.gitignore`; analysis and tools are tracked.

| Location | Responsibility | Access |
|---|---|---|
| `../cp231/` | CP2.31 research inputs | Read-only |
| `../cp25/` | CP2.5 research inputs | Read-only |
| `../reference-cp25_game_version/` | Reference implementation | Read-only |
| `../analysis/` | Persistent analysis databases and intermediate outputs | Writable |
| `../tools/` | Reusable research tooling | Writable |

## Getting started

Read `AGENTS.md`, `CURRENT-TASK.md` and the last 20 lines of `PROGRESS.md` before beginning work.

Consult the relevant knowledge, investigation and infrastructure records as required by the active assignment.

Current investigation: [CP2.31 RTTI dumper hang](investigations/rtti-dump-hang.md).
ArchiveSearch reference findings: [supplied CP2.5 package](investigations/archive-search/reference-cp25.md).

## Repository

- Research: `giorgioherma/results_engine2.31_port`
- Production: `giorgioherma/Gs-Cyberpunk2077_Optimizations`

Research and production repositories have independent ownership and execution boundaries.

## Documentation

This file provides navigation only. Permanent rules belong in `AGENTS.md`, execution plans in `CURRENT-TASK.md`, execution history in `PROGRESS.md`, and technical findings in their respective canonical locations.

Update navigation when the approved repository structure changes.
