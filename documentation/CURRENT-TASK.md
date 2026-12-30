# GCO — Native Engine Research

**Assignment:** NR-001  
**Phase:** Research infrastructure and ArchiveSearch investigation  
**Execution authority:** Local research only  
**Architectural authority:** Project owner  
**Supervision:** SOL  
**Executor:** Luna Codex

## 1. Objective

Establish a persistent, reproducible native engine research infrastructure for Cyberpunk 2077 CP2.31 and CP2.5.

The infrastructure must support systematic identification, analysis, comparison and validation of engine optimization opportunities.

ArchiveSearch indexing, as demonstrated by the reference CPU Optimizer 2077, is the first investigation and infrastructure validation target.

Do not implement production optimizations during this assignment.

## 2. Environment

Research workspace:

`D:\Users\grego\Cayberpunk 2077 Moding Project\AUTO-UPDATER\F-myLIFE`

Shared research repository:

`https://github.com/giorgioherma/results_engine2.31_port`

Local repository:

`F-myLIFE`

Branch: `main`

The research repository is separate from the GCO production repository. Its main branch is not subject to the production repository's frozen-main restriction.

CP2.31 and CP2.5 research inputs are supplied by the owner. Their identities are accepted. Record hashes for reproducibility rather than repeating identity investigations.

All game installations, staging directories, deployed mods and mod-manager application data remain strictly read-only.

## 3. Mandatory initialization

Before substantive research:

1. Read applicable AGENTS.md and CURRENT-TASK.md files.
2. Verify the actual workspace and repository.
3. Inspect existing analysis databases, tools, results and documentation.
4. Identify reusable infrastructure and canonical documentation owners.
5. Verify installed analysis tools and their versions.
6. Read the last 20 lines of `results/PROGRESS.md`.
7. Identify existing research that can eliminate duplicated work.

Do not create replacement infrastructure merely because existing infrastructure is unfamiliar.

If mandatory instructions are missing, record the absence and obtain the applicable project rules before proceeding beyond safe inventory.

## 4. Workspace organization

Preserve existing workspace directories.

- `cp231/`: immutable CP2.31 research inputs.
- `cp25/`: immutable CP2.5 research inputs.
- `reference-cp25_game_version/`: reference implementation.
- `analysis/`: writable local analysis workspace.
- `tools/`: reusable research tooling.
- `results/`: canonical research documentation and findings within the shared Git repository.

Do not relocate, duplicate or modify input files.

Inspect existing directory contents before creating subordinate structures.

## 5. Research repository structure

Establish the following logical responsibilities within `results/`, reusing suitable existing directories and documents:

- `AGENTS.md`: permanent engineering and research rules.
- `CURRENT-TASK.md`: active execution plan and acceptance criteria.
- `PROGRESS.md`: append-only execution history and handover.
- `README.md`: repository purpose, structure and navigation.
- `manifests/`: version-specific input identities and hashes.
- `knowledge/cp231/`: verified CP2.31 engine knowledge.
- `knowledge/cp25/`: verified CP2.5 engine knowledge.
- `knowledge/cross-version/`: independently supported cross-version mappings.
- `investigations/archive-search/`: ArchiveSearch-specific research and evidence.
- `infrastructure/`: documentation and schemas for reusable research infrastructure.
- `validation/`: reproducibility and validation records.

Within each version-specific knowledge directory, maintain separate native, REDscript and TweakDB knowledge domains.

Within the ArchiveSearch investigation, distinguish reference behavior, CP2.31 evidence, CP2.5 evidence and cross-version comparison.

Do not create empty directory trees, placeholder reports or duplicate documentation simply to satisfy the proposed structure.

## 6. Research infrastructure

### 6.1 Input manifests

Record:

- Game version.
- Relative input path.
- File size.
- SHA-256.
- Input classification.
- Relevant tool or framework version.

Maintain independent manifests for CP2.31 and CP2.5.

Verify input immutability after research operations.

### 6.2 Native analysis

Inspect available native analysis engines and existing databases before selecting an approach.

The infrastructure must support:

- Persistent analysis databases.
- Function identification and extraction.
- Disassembly and targeted decompilation.
- Cross-reference extraction.
- Call graph investigation.
- String and constant references.
- Module-relative addresses and RVAs.
- Function signatures and calling conventions.
- Repeatable targeted analysis.
- Cross-version candidate matching.

Avoid exhaustive manual decompilation of the entire executable.

Reuse persistent analysis state. Do not repeatedly analyze unchanged binaries.

Record the selected tools, versions, commands, limitations and reasons for selection.

### 6.3 REDscript knowledge

Establish searchable access to supplied vanilla REDscript sources.

Preserve source provenance and version separation.

Support lookup of classes, methods, fields, inheritance, call sites and native declarations.

Separate vanilla game sources from framework-provided scripts and mod sources.

Do not classify Codeware or other framework sources as vanilla game code.

### 6.4 TweakDB knowledge

Inspect supplied TweakDB inputs and available extraction tooling.

Establish searchable access to records, flats, types and references where supported by the actual inputs.

Preserve game-version provenance.

Do not invent records, infer unsupported schemas or treat modded caches as verified vanilla data.

### 6.5 Persistent engine knowledge

Maintain machine-readable records alongside concise human-readable documentation.

Every native function record should support:

- Unique research identifier.
- Game version and module identity.
- Input binary hash.
- RVA or equivalent stable binary-relative locator.
- Known or candidate function name.
- Signature and calling convention.
- Relevant callers and callees.
- Supporting evidence.
- Confidence classification.
- Outstanding uncertainties.
- Validation status.

Distinguish verified facts, supported candidates and unknowns.

Cross-version similarity does not establish semantic equivalence.

## 7. First investigation — ArchiveSearch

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


## 7A. Supplemental investigation — CP2.31 RTTI dumper hang

This work item was explicitly added by the project owner after the NR-001 plan was established. Keep it in this file as the sole execution plan. The supplied raw dump is local evidence only and must never be published.

Input dump: `analysis/Cyberpunk2077.DMP` (CP2.31 modded process).

Investigate the RTTI dumper exporter hang using the dump and the existing RTTI dumper / explorer infrastructure. Prioritize:

- Full thread stacks, wait states and the actual stalled C# exporter thread.
- Thread 13472 (`0x34A0`) and its network I/O wait; test whether this is causal or incidental.
- Open handles for `$LuaProxy$IScriptable.cs` and `cp77enums.cs`.
- Correlation with the RTTI dumper source and exporter execution order.
- Completeness and consistency of JSON and text exports.

Establish the failure mechanism from evidence before proposing a change. Do not modify the raw dump, game inputs, game installations or deployed mod files. Diagnostic tools may be installed or configured only within workspace boundaries. Keep the 11.5 GB dump local; publish only scoped diagnostic metadata, analysis tooling and findings that do not contain raw memory or protected game data.

Supplemental acceptance criteria:

- RTTI01: Dump format, target architecture/process context and available streams verified without changing the dump.
- RTTI02: Exporter thread and all relevant thread wait/stack evidence identified, or a specific tool/evidence limitation documented.
- RTTI03: Thread 13472 network wait and both requested file handles correlated against source and execution order.
- RTTI04: JSON and text export completeness checked against exporter behavior and available output artifacts.
- RTTI05: Failure mechanism supported by evidence; alternatives and unresolved facts separated.
- RTTI06: Raw dump remains local and unchanged; only permitted diagnostic summaries/tooling are published.
## 8. Publishing policy

Follow the repository synchronization rules in `results/AGENTS.md`. Publish all research outputs at meaningful milestones, including generated data, analysis artifacts and tooling. The root `.gitignore` excludes only the three original input directories. Do not introduce additional arbitrary exclusions or publication gates. Record technical or redistribution limitations in `PROGRESS.md`.

## 9. Execution milestones

These are reporting and synchronization points, not execution stops. Continue authorized work independently.

### Checkpoint 1 — Initialization

Complete workspace verification, infrastructure inventory, input manifests and repository structure.

Demonstrate that existing tools and research are reused.

Commit research results and report the commit identifier.

### Checkpoint 2 — Reference and candidate mapping

Complete reference behavior analysis and independently supported candidate mappings for both game versions.

Publish evidence and unresolved questions.

### Checkpoint 3 — Semantic contract

Complete the ArchiveSearch correctness and compatibility investigation to the extent supported by available evidence.

Identify remaining discriminating experiments.

### Checkpoint 4 — Research acceptance

Publish a version-specific feasibility assessment and evidence package.

Production implementation requires separate authorization.

## 10. Acceptance criteria

- AC01: Workspace, repository and applicable instructions verified.
- AC02: Independent SHA-256 input manifests established.
- AC03: Existing infrastructure inventoried and reused where suitable.
- AC04: Persistent native analysis capability demonstrated.
- AC05: Searchable REDscript and TweakDB capability established or specific blockers documented.
- AC06: Reference ArchiveSearch behavior supported by evidence.
- AC07: CP2.31 and CP2.5 candidate mappings independently established.
- AC08: Semantic invariants and failure boundaries documented.
- AC09: Verified facts, predictions and unknowns explicitly separated.
- AC10: Research commands, tool versions and outputs reproducible.
- AC11: Input immutability verified.
- AC12: No unauthorized production changes or publication of restricted data.

## 11. Engineering discipline

Work autonomously within the approved scope.

After two materially different failed attempts, stop speculative fixes, reassess assumptions and identify the next discriminating experiment.

Continue independent work where possible.

Do not introduce unnecessary abstractions, duplicate tools, new CI workflows or unapproved dependencies.

Maintain this file as the sole active execution plan. Append execution updates to `PROGRESS.md`; do not store live progress here.

## 12. Reporting

At each meaningful milestone report:

- Completed work.
- Reused infrastructure.
- New verified findings.
- Evidence locations.
- Validation performed and actual results.
- Failed attempts.
- Remaining uncertainties and blockers.
- Repository commit identifier.
- Next authorized action.

Do not equate activity, successful extraction or successful compilation with research acceptance.
