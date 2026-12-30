# GCO — Native Engine Research

**Assignment:** NR-001 — infrastructure preparation and qualification
**Branch:** main, giorgioherma/results_engine2.31_port
**Executor:** Luna Codex; owner retains architectural authority.

## Active scope

Prepare a complete, persistent, locally executable research environment for CP2.31 and CP2.5. No optimization research, ArchiveSearch candidate mapping, new RTTI captures, dumper repair, hooks or production changes until the owner explicitly authorizes research. Generic tool qualification and indexing are authorized. Continue independent preparation autonomously.

Read root AGENTS.md, documentation/AGENTS.md, FILE-MANIFEST.md and the last 20 lines of PROGRESS.md. Use the manifest as canonical path inventory. Both installations and supplied inputs are owner-accepted; do not repeat installation integrity investigations. Preserve input immutability and record provenance as needed for reproducibility.

## Preparation work

1. Inventory and reuse existing tools, address maps, manifests, scripts, databases and results. Check actual installed versions and availability. Inspect existing compiler/runtime infrastructure if locally available before duplicating capabilities.
2. Qualify RTTI Diff Explorer CLI and project-scoped stdio MCP (contract 1.1); use its packaged CLI/MCP docs. Register only required input/report roots through the supported approval mechanism. Keep vanilla and modded datasets distinct. Use existing comparison and bounded evidence tools; supplement only missing general entity lookup. CP2.31 modded JSON/text accepted; registry coverage unverified. No further dump investigation required.
3. Establish persistent native analysis using Ghidra/PyGhidra and compatible JDK, subject to local availability and qualification. Reuse address-map lookup and CDB/WinDbg. Maintain separate version/module projects, support RVA lookup, functions, disassembly, targeted decompilation, callers/callees, references and signatures. Do not exhaustively export decompilation or investigate optimization candidates.
4. Establish searchable REDscript and TweakDB indexes, preserving source locations, types, records, references and framework/mod provenance. Reuse existing parsers and ripgrep. Do not classify Codeware as vanilla. Use SQLite/FTS5 where suitable rather than duplicate existing engines.
5. Qualify WolvenKit CLI or existing suitable archive parser. Read external archive roots in FILE-MANIFEST.md without copying or modifying them. Build separate metadata indexes for CP2.31 and CP2.5, preserving archive/resource identities, duplicates and source categories; record precedence only where supported, not inferred. No ArchiveSearch behavior investigation.
6. Provide concise reproducible commands for inventory, indexing, targeted queries, status and validation. Reuse native tool APIs and existing MCP rather than create competing systems. Store generated analysis in analysis/, reusable tooling in tools/, evidence in results/. Update FILE-MANIFEST.md as resources change.
7. Qualify each domain with representative non-candidate queries, repeatability, version isolation, output correctness, provenance and read-only input access. Reuse persistent state across sessions; rebuild only when relevant inputs change.

## Acceptance

- Toolchain versions, configuration, commands and limitations documented; required tools actually run.
- RTTI CLI/MCP operational with bounded queries and version/source separation.
- Persistent native projects support representative queries independently for both versions.
- REDscript, TweakDB and archive indexes support representative lookups independently for both versions.
- Repeated queries reuse persistent state; outputs are validated and reproducible.
- No protected inputs modified; no unauthorized production or candidate research.
- Generated artifacts, tooling, validation and documentation synchronized at meaningful milestones, subject to rights, credentials and technical limits. Record specific unsynchronized outputs and reasons.
- Report unresolved blockers without claiming qualification. Append progress entries of at most 20 lines. Research remains on hold after preparation until owner authorization.

## Closed supplemental investigation

CP2.31 RTTI dump hang investigation is closed by owner decision. Preserve existing evidence in results/investigations/rtti-dump-hang.md and historical diagnostics. Raw process memory remains local. JSON/text accepted; no further captures or exporter repairs required.

## Deferred investigation — ArchiveSearch (not authorized for execution)

### Stage A: Reference implementation

Inspect the supplied CPU Optimizer 2077 reference.

Determine:

- What ArchiveSearch indexing actually changes.
- Which engine execution path it intercepts.
- How it activates.
- What data it indexes.
- How it handles lookup, initialization and fallback.
- Whether CP2.31 activation is disabled and, if recoverable, why.

Distinguish observed reference behavior from inferred intent.

Crashes associated with other reference optimizations do not independently establish ArchiveSearch incompatibility.

### Stage B: CP2.5 engine mapping

Identify candidate native functions associated with the reference implementation.

Establish relevant call paths, cross-references, signatures and binary-relative addresses.

Record supporting evidence and unresolved assumptions.

### Stage C: CP2.31 engine mapping

Independently identify equivalent or related CP2.31 execution paths.

Do not copy CP2.5 offsets, layouts or signatures into CP2.31 records.

Use cross-version comparison as supporting evidence, not proof.

### Stage D: Semantic contract

Investigate:

- ABI and calling conventions.
- Resource identifier representation.
- Archive ownership and lifetimes.
- Lookup ordering and archive precedence.
- Duplicate resource identifiers.
- Index construction and invalidation.
- Archive registration and mutation.
- Synchronization and concurrent access.
- Error handling and fallback behavior.
- Modded archive compatibility.
- Memory and initialization costs.

Identify which properties must remain invariant for a GCO-owned implementation.

Do not implement hooks or production patches.

### Stage E: Comparative assessment

Determine whether an independently designed GCO implementation appears technically feasible for each game version.

Document measurable hypotheses, required experiments, unresolved risks and potential failure boundaries.

Do not claim performance improvements without measurements.



The above deferred stages are retained for future owner authorization only; they are not current acceptance criteria.
