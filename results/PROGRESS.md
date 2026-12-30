# GCO — Execution Progress

Append concise progress records after material work, decisions, validation, failures and before ending a session.

Each entry must be self-contained and contain no more than 20 lines. Reference canonical evidence instead of reproducing it.

---

## NR-001 | Initialization

- Status: READY
- Completed: Local Git repository initialized and remote tracking established.
- Active phase: Research infrastructure.
- Validation: Initial Git push successful.
- Decisions: Local research with GitHub synchronization.
- Blockers: None established.
- Evidence: Repository initialization.
- Next action: Inventory existing workspace and research infrastructure.

## NR-001 | 2026-12-30 | Initialization handover
- Status: ACTIVE; initialization incomplete.
- Prior local inventory: expected workspace directories present; analysis/tree.txt exists; tools empty at inventory time.
- Prior tool inventory: Git, gh, Python and ripgrep available; Ghidra, IDA, redscript and standalone 7-Zip not found on PATH (installation status unknown).
- Prior attempt stopped because AGENTS.md was absent and repository privacy was a prerequisite; no input hashes or research artifacts generated.
- Verified remotely: workspace-level Git tree on main; canonical instructions now present under results/; root .gitignore excludes only cp25/, cp231/ and reference-cp25_game_version/.
- Decision: owner removed privacy prerequisite and mandatory review stops; publish all research outputs subject to credentials, rights and technical limits.
- Validation: remote tree and documentation inspected; local state after migration not independently verified.
- Blockers: previous instruction/publication gates superseded; native analysis tool availability remains unknown.
- Evidence: prior initialization inventory migrated from CURRENT-TASK.md; pre-cleanup Git revision 60722533eeb0d90ddeb794c3b4fff66a69f3b109.
- Next action: pull latest main, read instructions and resume infrastructure inventory; establish manifests and available analysis capabilities without repeating verified work.

## NR-001 / RTTI-01 | 2026-12-30 | Dump and export analysis
- Status: ACTIVE; snapshot mechanism supported, exact loaded source not matched.
- Verified: x64 full-memory minidump, 94 threads; CDB 10.0.28000.1839 used with local symbols; raw dump remains local and unmodified.
- Thread 13472 (`0x34A0`) is in Winsock `select` with negligible CPU use; no evidence makes this network wait causal.
- GameThread waits on an AppearanceRuntimePlugin mutex while thread `0xD5E0` is in synchronous `WriteFile`/`fflush` on the same lock path; buffer begins with plugin mount-log text.
- Supplied output tree: JSON 22,120/22,120 parse, text 22,120/22,120 nonempty, normalized paths match; two requested C# outputs are short incomplete prefixes. ZIP CRC passes and omits those two files.
- Source sequence in local Explorer Edition supports text -> JSON -> C#, but its Alternative DLL is not the loaded `RED4.RTTIDumper-2.31.dll`; source identity remains unproven.
- Owner-reported ZIP error names the same two C# files and says another process had them open; archive omission and incomplete prefixes corroborate concurrent unavailability, but not that packaging caused the game stall.
- Decisions: keep raw dump, output files and raw debugger logs local; publish scoped findings and parser only.
- Evidence: `investigations/rtti-dump-hang.md`; local logs under `analysis/rtti-dump-*.log`; supplied artifacts under `analysis/dumps/`.
- Blockers/uncertainties: no exact loaded DLL/source, handle data omits object names, archive error does not identify the owning process, static dump cannot prove duration or permanent I/O blockage.
- Next action: publish this diagnostic milestone, then continue independent NR-001 infrastructure and ArchiveSearch research; request exact loaded binary or time-separated capture only if stronger causal proof is needed.

## NR-001 | 2026-12-30 | ArchiveSearch reference pass
- Status: ACTIVE; reference behavior summarized; engine mapping remains open.
- Verified from supplied reference files: README describes indexing archive contents and skipping archives unable to contain the file, with lookup winner preserved; README reports no change below 32 archives.
- Reference author reports 2,471-archive lookup and save-load CPU-work measurements; these are not independently reproduced.
- CP2.5 reference INI requests `ArchiveSearch=1`, but the supplied log says the fix was left out because this game version differed.
- Both versioned address maps return zero literal `ArchiveSearch` symbol matches; this does not exclude differently named engine functions.
- Infrastructure inventory: reusable version-specific maps, RTTI exports, Python address-map lookup and source search exist; no persistent native-analysis database or Ghidra/IDA/Capstone tool was found in the workspace/PATH checks. CDB is installed and was used for the dump.
- Evidence: `investigations/archive-search/reference-cp25.md`; reference package and `tools/query_address_map.py`.
- Decisions: treat README performance and ordering statements as claims until independently validated; keep CP2.5 and CP2.31 mappings independent.
- Blockers: no reference implementation source/symbols and no static disassembler/database currently available.
- Next action: inspect available native binaries/maps for a CP2.5 candidate path; separately inventory searchable REDscript/TweakDB inputs and persistent analysis options.
