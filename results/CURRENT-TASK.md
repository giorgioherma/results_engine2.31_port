# GCO — Native Engine Research

**Assignment:** NR-001  
**Status:** Active  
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

`F-myLIFE\results`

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
6. Verify repository visibility before publishing research.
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
- `results/`: GitHub-connected research knowledge repository.

Do not relocate, duplicate or modify input files.

Inspect existing directory contents before creating subordinate structures.

## 5. Research repository structure

Establish the following logical responsibilities within `results/`, reusing suitable existing directories and documents:

- `AGENTS.md`: permanent engineering and research rules.
- `CURRENT-TASK.md`: active execution plan and progress.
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

## 8. Publishing policy

The shared repository contains research knowledge, not bulk game data.

Keep the following local:

- Game executables and libraries.
- Proprietary game assets.
- Raw game caches.
- Complete decompiled game source collections.
- Large native analysis databases.
- Credentials and private configuration.
- Temporary extraction outputs.

Publish only approved research summaries, permitted derived metadata, manifests, schemas, reproducibility records and appropriately scoped tooling.

Configure `.gitignore` and inspect staged files before every commit.

Verify that the repository is private before publishing substantive research.

Do not use unrestricted `git add .` without reviewing the resulting staged contents.

## 9. Execution checkpoints

### Checkpoint 1 — Initialization

Complete workspace verification, infrastructure inventory, input manifests and repository structure.

Demonstrate that existing tools and research are reused.

Commit approved results and report the commit identifier.

### Checkpoint 2 — Reference and candidate mapping

Complete reference behavior analysis and independently supported candidate mappings for both game versions.

Publish evidence and unresolved questions.

### Checkpoint 3 — Semantic contract

Complete the ArchiveSearch correctness and compatibility investigation to the extent supported by available evidence.

Identify remaining discriminating experiments.

### Checkpoint 4 — Research acceptance

Submit a version-specific feasibility assessment and evidence package for supervisory review.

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

Maintain this file as the sole active execution plan. Update progress in place rather than creating parallel plans.

## 12. Reporting

At each checkpoint report:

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

## 13. Current progress

### Checkpoint 1 — Initialization (in progress; blocked before substantive research)

- [x] Verified the requested workspace path and the expected `cp231/`, `cp25/`, `reference-cp25_game_version/`, `analysis/`, `tools/` and `results/` directories.
- [x] Verified `results/` is a Git repository on `main`, tracking `origin/main` at initial commit `491174a` (`Initialize GCO engine research repository`).
- [x] Verified the configured GitHub remote is `giorgioherma/results_engine2.31_port`.
- [x] Inspected the workspace and parent tree for `AGENTS.md`; none was found. Per mandatory initialization, project rules must be obtained before proceeding beyond safe inventory.
- [x] Queried GitHub repository metadata: visibility is `public`. This violates the publishing prerequisite; do not stage or push research until privacy is corrected and reverified.
- [x] Safe inventory: `analysis/` contains only `tree.txt` (a captured workspace tree); `tools/` is empty; `results/` contains this plan and no existing research/tooling. The CP2.31, CP2.5 and reference input roots exist with supplied subdirectories. No inputs were opened for modification.
- [x] Command-path inventory found Git, GitHub CLI, Python and ripgrep. `ghidraRun`, `analyzeHeadless`, `ida64`, `redscript`, and standalone 7-Zip commands were not found on PATH; this does not establish that no separately installed GUI or bundled analysis tools exist.
- [ ] Verify repository privacy before publication — **blocked: repository is public**.
- [ ] Obtain applicable project rules — **blocked: no `AGENTS.md` found**.
- [ ] Identify canonical documentation owners and reusable native, REDscript and TweakDB infrastructure — **not yet assessed beyond safe inventory**.
- [ ] Establish independent CP2.31 and CP2.5 input manifests and verify input immutability.
- [ ] Validate persistent native analysis capability.
- [ ] Validate searchable REDscript and TweakDB capability or document specific blockers.
- [ ] Establish research repository structure using existing suitable files/directories.
- [ ] Commit and push approved Checkpoint 1 results after privacy and instruction gates are cleared.

Checkpoint 1 is not complete. No input hashes or research artifacts have been generated. No repository files have been staged, committed, or pushed during this checkpoint attempt. Stop for supervisory review.

### Later checkpoints

- [ ] ArchiveSearch reference investigated.
- [ ] CP2.5 candidate mappings established.
- [ ] CP2.31 candidate mappings established.
- [ ] Semantic contract established.
- [ ] Research acceptance completed.