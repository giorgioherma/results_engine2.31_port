# GCO — Native Engine Research File Manifest

**Repository:** `giorgioherma/results_engine2.31_port`  
**Branch:** `main`  
**Last updated:** 2026-12-30  
**Purpose:** Canonical resource inventory and workspace navigation.

## 1. Workspace

Local workspace and Git repository root:

```text
D:\Users\grego\Cayberpunk 2077 Moding Project\AUTO-UPDATER\F-myLIFE
```

All internal paths in this document are relative to the workspace root unless explicitly identified as external paths.

Original research inputs and game installations are strictly read-only. Generated analysis, research tooling, documentation and results belong in their designated writable directories.

## 2. Workspace structure

```text
F-myLIFE/
├── .gitignore
├── AGENTS.md
├── analysis/
├── cp231/
├── cp25/
├── cpu_optimizer2077_for_250-original_mod/
├── documentation/
├── results/
└── tools/
```

| Directory | Responsibility | Access |
|---|---|---|
| `analysis/` | Generated analysis, databases and diagnostics | Read/write |
| `cp231/` | CP2.31 research inputs | Read-only |
| `cp25/` | CP2.5 research inputs | Read-only |
| `cpu_optimizer2077_for_250-original_mod/` | Original reference implementation | Read-only |
| `documentation/` | Canonical project documentation and inventories | Read/write |
| `results/` | Research findings and validation evidence | Read/write |
| `tools/` | Research tooling and infrastructure | Read/write |

## 3. CP2.31 research inputs

**Game version:** 2.31  
**Environment:** Operational, modded installation.  
**Workspace directory:** `cp231/`

### 3.1 Runtime type information

```text
cp231/cp231_rtti_dump/
├── vanilla/
│   ├── cpp/
│   ├── csharp/
│   ├── json/
│   ├── nativedb/
│   └── text/
└── modded/
    ├── json/
    └── text/
```

The vanilla dataset represents the baseline runtime reflection environment.

The modded dataset represents the installed mod environment, including additional registered runtime types and functions.

JSON is the preferred structured analysis input. Text provides a human-readable reference. Other available formats provide supplementary representations.

The modded JSON and text exports are accepted research inputs. Complete runtime registry coverage has not been independently established. Incomplete C# and NativeDB exports are not required.

### 3.2 REDscript and TweakDB

```text
cp231/
├── r6_cache231/
└── redmod231_vanilla_decomp/
    ├── bin/
    ├── scripts/
    └── tweaks/
```

| Resource | Purpose |
|---|---|
| `r6_cache231/` | Captured game cache and compiled runtime inputs |
| `redmod231_vanilla_decomp/bin/` | REDmod binaries and associated resources |
| `redmod231_vanilla_decomp/scripts/` | Decompiled vanilla REDscript sources |
| `redmod231_vanilla_decomp/tweaks/` | Vanilla TweakDB source data |

Preserve base-game and expansion boundaries where represented in the source datasets.

### 3.3 Native engine and framework

```text
cp231/
├── x64v231-exe_and_addersses/
└── RED4ext-2380-1-30-0-1773082858/
```

| Resource | Purpose |
|---|---|
| Native executable and address resources | Native engine analysis and address resolution |
| RED4ext 1.30.0 | Version-specific runtime framework reference |

Additional files and exact filenames are indexed in `documentation/tree.txt`.

## 4. CP2.5 research inputs

**Game version:** 2.5  
**Environment:** Operational, purged vanilla installation.  
**Workspace directory:** `cp25/`

### 4.1 Runtime type information

```text
cp25/cp250_rtti_dump/
└── vanilla/
    ├── cpp/
    ├── csharp/
    ├── json/
    ├── nativedb/
    └── text/
```

This dataset represents the CP2.5 vanilla runtime environment.

No modded CP2.5 RTTI dataset is required under the current research scope.

### 4.2 Additional research resources

The CP2.5 input directory contains the following resource categories:

| Resource category | Purpose |
|---|---|
| Game cache | Compiled runtime inputs |
| REDmod binaries | Version-specific REDmod tooling |
| Decompiled vanilla scripts | REDscript analysis |
| Vanilla tweak sources | TweakDB analysis |
| Native executables and address resources | Native engine analysis |
| RED4ext distribution | Runtime framework reference |

Exact primary paths:

```text
cp25/
├── r6_cache250/
├── RED4ext 2380 1.32.3 2026-12-20T00-48Z 3dwHd9KDq/
├── redmod250_vanilla_decomp/
│   ├── bin/
│   ├── scripts/
│   └── tweaks/
└── x64v250-exe_and_addresses/
```

The supplied scripts tree includes `mods/codeware/`; preserve framework provenance separately from vanilla. Use the detailed inventories for individual filenames.

CP2.5 resources must not be substituted for CP2.31 resources without explicit cross-version analysis.

## 5. External game archives

Original game archives remain in their existing installations. They are not duplicated into the workspace.

### 5.1 CP2.31

```text
D:\Games\PC\Cyberpunk 2077\archive\pc
```

```text
archive/pc/
├── content/
├── ep1/
└── mod/
```

All three directories are populated.

| Directory | Content |
|---|---|
| `content/` | Vanilla base-game archives |
| `ep1/` | Phantom Liberty expansion archives |
| `mod/` | Installed mod archives |

### 5.2 CP2.5

```text
D:\Users\grego\Cyberpunk 2077 - 2.5 EDGERUNNER 2\Cyberpunk 2077\archive\pc
```

The installation has been purged of deployed mods and provides the vanilla archive environment.

### 5.3 Archive access policy

- Original archives are strictly read-only.
- Do not copy entire archive collections into the workspace.
- Do not create hardlinks or junctions to protected inputs.
- Generated archive indexes, databases, metadata and analysis belong in `analysis/`.
- Research findings and validation evidence belong in `results/`.
- Extract individual resources only when required by an authorized assignment.
- Maintain independent CP2.31 and CP2.5 archive datasets.
- Preserve archive ownership, precedence and vanilla/modded distinctions.

## 6. External installation resources

| Resource | Absolute path |
|---|---|
| CP2.31 installation | `D:\Games\PC\Cyberpunk 2077` |
| CP2.31 Vortex staging | `D:\Vortex Mods` |
| CP2.5 installation | `D:\Users\grego\Cyberpunk 2077 - 2.5 EDGERUNNER 2\Cyberpunk 2077` |
| CP2.5 Vortex staging | `D:\Users\grego\Cyberpunk 2077 - 2.5 EDGERUNNER 2\Vortex_Staging` |
| Vortex application data | `C:\Users\grego\AppData\Roaming\Vortex` |

All listed external resources are strictly read-only.

The owner confirms that both game installations are operational and that the supplied datasets are the designated research inputs.

## 7. Reference implementation

```text
cpu_optimizer2077_for_250-original_mod/
├── CpuOptimizer2077.dll
├── CpuOptimizer2077.ini
├── CpuOptimizer2077.log
├── CpuOptimizer2077_Fixes.ini
├── LICENSE RED4ext.SDK.txt
└── README.txt
```

Original CPU Optimizer 2077 distribution for CP2.5.

This resource is retained for understanding existing optimization approaches, configuration, behavior and compatibility boundaries.

It is not a production dependency or authorization to reproduce its implementation.

The entire directory is read-only and excluded from Git synchronization.

## 8. Research tooling

```text
tools/
└── RTTI/
    ├── v231-v250_rtti_diff/
    │   ├── apk/
    │   └── source/
    ├── v231-v250_rtti_explorer/
    │   ├── apk/
    │   └── source/
    ├── v231_rtti_dumper/
    │   ├── apk/
    │   └── source/
    └── v250_rtti_dumper/
        ├── apk/
        └── source/
```

### 8.1 RTTI Diff Explorer

Location: `tools/RTTI/v231-v250_rtti_diff/`

Important resources:

- `apk/RTTIDiffExplorer.exe` — graphical application.
- `apk/RTTIDiffExplorer.Cli.exe` — command-line application.
- `apk/docs/` — architecture, CLI and MCP documentation.
- `apk/schemas/` — structured output schemas.
- `source/` — implementation, tests and build infrastructure.

Purpose: structured RTTI comparison, compatibility classification, source evidence navigation and cross-version analysis.

The graphical executable remains local because it exceeds GitHub's individual file size limit. Its distribution ZIP is retained in the repository.

### 8.2 RTTI Dumper Explorer Edition

Location: `tools/RTTI/v231-v250_rtti_explorer/`

Contains the alternative RTTI dumper distribution, configuration, source code, writer implementations and structured export contracts.

The actual runtime distribution supplied is targeted at CP2.31. Do not assume CP2.5 runtime compatibility from the directory name.

### 8.3 Version-specific RTTI dumpers

| Directory | Runtime target |
|---|---|
| `tools/RTTI/v231_rtti_dumper/` | CP2.31 |
| `tools/RTTI/v250_rtti_dumper/` | CP2.5 |

Both contain original distributions, source code, licensing documentation and build information.

### 8.4 Toolchain management

Additional research tools and infrastructure belong under `tools/`.

Reuse existing tools before introducing alternatives. Record installed versions, invocation requirements, supported formats and generated output locations.

Tool presence does not establish operational qualification.

## 9. Analysis workspace

Location: `analysis/`

This is the designated writable workspace for:

- Native analysis databases.
- Disassembly and decompilation outputs.
- Cross-references and call graphs.
- Searchable RTTI indexes.
- Searchable REDscript and TweakDB indexes.
- Archive metadata and resource indexes.
- Diagnostic logs.
- Intermediate research artifacts.
- Validation and reproducibility data.

Maintain independent version-specific datasets and explicit source provenance.

Existing RTTI dump diagnostic logs are retained as historical evidence.

Persistent analysis infrastructure must be established and qualified before optimization research begins.

## 10. Research results

Location: `results/`

```text
results/
├── investigations/
└── manifests/
```

This directory owns research findings, technical evidence, generated research manifests and validation results.

Detailed technical findings must have a canonical location. Do not duplicate them in progress records or task plans.

Publish generated research outputs at meaningful milestones, subject to technical repository limits, applicable redistribution rights and credential protection.

## 11. Documentation ownership

```text
documentation/
├── AGENTS.md
├── README.md
├── CURRENT-TASK.md
├── PROGRESS.md
├── FILE-MANIFEST.md
├── tree.txt
└── tree_dir.txt
```

| File | Responsibility |
|---|---|
| Root `AGENTS.md` | Agent initialization and workspace entry point |
| `documentation/AGENTS.md` | Permanent research operating instructions |
| `documentation/README.md` | Project purpose and navigation |
| `documentation/CURRENT-TASK.md` | Active objectives, scope and acceptance criteria |
| `documentation/PROGRESS.md` | Append-only execution history and handover |
| `documentation/FILE-MANIFEST.md` | Resource locations, ownership and access boundaries |
| `documentation/tree.txt` | Detailed file and directory inventory |
| `documentation/tree_dir.txt` | Detailed directory-only inventory |

Use this manifest for initial resource discovery.

Consult the detailed inventories only when exact filenames or deeper directory structures are needed. Do not load the entire file-level inventory during routine initialization.

## 12. Git synchronization boundaries

Repository:

```text
https://github.com/giorgioherma/results_engine2.31_port
```

Branch: `main`

Current intentional exclusions:

```gitignore
/cp231/
/cp25/
/reference-cp25_game_version/
/cpu_optimizer2077_for_250-original_mod/
/tools/RTTI/v231-v250_rtti_diff/apk/RTTIDiffExplorer.exe
```

The original `reference-cp25_game_version/` exclusion is retained for the historical reference input location.

Original game inputs remain local. Generated research data, tooling, documentation, analysis artifacts and validation evidence are synchronized.

Do not introduce blanket exclusions for generated databases, logs, JSON files or research outputs.

Record the location and reason for any resource that cannot be synchronized.

## 13. Manifest maintenance

Update this document when:

- A significant resource is added, removed, renamed or relocated.
- A game version or dataset classification changes.
- A new external input location is registered.
- A research tool or persistent analysis system is established.
- Resource ownership or access permissions change.
- Git publication boundaries change.

Keep the manifest concise. Map significant resources rather than individual generated files.

Refresh the detailed tree inventories after material workspace restructuring.

Execution progress belongs in `PROGRESS.md`. Active assignments belong in `CURRENT-TASK.md`. Technical findings belong in their canonical research records.

## 14. Current preparation status

The workspace inputs and existing RTTI tooling have been assembled.

Repository synchronization completed at commit `15fc20b`.

Remaining preparation: persistent analysis infrastructure and toolchain qualification under CURRENT-TASK.md.

Optimization research and implementation remain on hold until workspace preparation is complete.