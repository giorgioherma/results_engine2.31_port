# RTTI Diff Explorer

RTTI Diff Explorer compares two RED4.RTTIDumper snapshots and reports observable
REDengine RTTI API changes. It is a Windows x64 desktop and command-line tool
with an interactive, standalone HTML report. Codex or another AI agent is not
required.

## What it reports

- classes, global and class functions, properties, enums, and bitfields;
- added, removed, and modified entities;
- explainable `Breaking`, `ReviewRequired`, `Compatible`, and `Informational`
  classifications;
- JSON for automation, Markdown for review, and an offline interactive HTML
  report with search, filters, grouping, sorting, deep links, and inspectors;
- a read-only native Old/New source workspace for one selected change, with
  bounded JSON navigation and truthful location diagnostics.

The compatibility levels describe observable RTTI source/API fields only. They
do **not** prove ABI, memory-layout, native-hook, behavioral, or runtime
compatibility. Game-version labels are supplied by the user and are recorded as
unverified declarations.

## Requirements

- Windows x64;
- two compatible RED4.RTTIDumper directory trees or ZIP archives.

The public binary is self-contained and bundles the required .NET runtime. End
users do not need to install .NET, Node.js, Codex, CET, RED4ext, or Cyberpunk
2077 to compare existing dumps.

## Quick start

Double-click `RTTIDiffExplorer.exe` to open the WPF desktop interface. WPF is
the sole graphical presentation layer and uses the Windows GUI subsystem, so it
does not allocate a console window. `RTTIDiffExplorer.Cli.exe` is the dedicated
console host for CLI automation and local MCP. Fresh installs
use `<Documents>\DShadow\RTTI Diff Explorer\Dumps` for user-provided dumps and
`<Documents>\DShadow\RTTI Diff Explorer\Reports` for generated reports. Use
**Open dumps folder**, copy compatible folders or ZIP archives there, then
**Refresh**. Labels are user declarations, visibly unverified; vanilla/modded
status is not inferred.

After generating or selecting a valid report, open **Explore**, select a change,
then activate the **Old**, **New**, or **Compare** inspector tab. Explorer finds
directory and ZIP candidates only inside managed or explicitly allowed roots,
then requires their content fingerprint to match the report before reading a
bounded source document. `Exact` highlights a verified entity range;
`DocumentOnly` opens the verified document without claiming an exact line.
`Ambiguous`, `MissingSide`, `SourceChanged`, and `SourceUnavailable` are shown
as limitations instead of guessed source locations. The workspace is read only:
it never edits a dump and does not provide an editor goto-line command.

If only the legacy `<Documents>\DShadow\RTTI Diff Analyzer` data root exists,
the GUI uses its dumps and reports in place and shows a warning. If both data
roots exist, the Explorer root takes precedence and the warning identifies the
untouched legacy location. Dump and report trees are never moved, merged,
deleted, or duplicated automatically.

Settings and logs use `<LocalAppData>\DShadow\RTTI Diff Explorer`. When the new
settings file is absent, supported legacy settings can be written atomically to
the new location as schema 2; the legacy settings file remains intact. Existing
Explorer settings take precedence. Settings contain preferences, recent source
paths, and additional allowed roots, without dump or report contents.

Extract the release ZIP, open PowerShell in that directory, and run:

```powershell
.\RTTIDiffExplorer.Cli.exe compare `
  --old "C:\RTTI Dumps\2.31.zip" `
  --new "C:\RTTI Dumps\2.5.zip" `
  --old-label "Cyberpunk 2077 2.31" `
  --new-label "Cyberpunk 2077 2.5" `
  --output ".\reports\2.31-to-2.5" `
  --format all `
  --open
```

Run `.\RTTIDiffExplorer.Cli.exe --guided` for console prompts. Run
`.\RTTIDiffExplorer.Cli.exe --help` for automation options.
See [docs/CLI.md](docs/CLI.md) for the complete contract and exit codes.

## Optional AI connection

The **AI Connection** page can connect Codex globally or for one selected
project after showing an exact preview and receiving explicit confirmation. It
also exports vendor-neutral JSON/TOML for other `stdio` MCP clients. The local
server exposes a 15-tool, contract 1.1 surface for listing approved folders,
dumps, and reports; searching changes by factual domain; summarizing affected
owners; retrieving fingerprint-verified bounded source fragments; comparing
two registered dumps; and exporting context packs.
It starts no HTTP listener and requires no token. See
[docs/MCP.md](docs/MCP.md) for setup, tool contracts, privacy, and disconnect
instructions.

To export a compact, deterministic context pack for a modder or an AI agent,
copy a stable change ID from the JSON/HTML report and run:

```powershell
.\RTTIDiffExplorer.Cli.exe context `
  --report ".\reports\2.31-to-2.5" `
  --change "change-0123456789abcdef" `
  --output ".\change-context.json"
```

This export is bounded, contains explainable navigation evidence, and never
embeds a complete dump. The native and MCP workflows can add exact Old/New
fragments only while the corresponding directory or ZIP remains available and
its fingerprint still matches. Report-only CLI exports state that fragments are
unavailable instead of inventing them.

## Output and privacy

A successful `--format all` run writes:

- `rtti-diff-navigation.json` — separately versioned, evidence-backed domain annotations;
- `rtti-diff-manifest.json` — artifact hashes and source identities;
- `rtti-diff-report.json` — canonical machine-readable result;
- `rtti-diff-report.md` — review-oriented summary;
- `rtti-diff-report.html` — self-contained interactive report.

The release also includes four public JSON Schemas for automation and agent
validation:

- `schemas/rtti-diff-report.schema.json`;
- `schemas/rtti-diff-manifest.schema.json`;
- `schemas/rtti-diff-navigation.schema.json`;
- `schemas/rtti-context-pack.schema.json`.

Processing is local and offline. The tool does not upload dumps, reports, file
paths, or telemetry. Reports can reveal RTTI names and user-supplied labels, so
review them before sharing. The original dumps are read only and are never
copied into the output or release package.

## Windows SmartScreen

Public V1 binaries are unsigned and may trigger Microsoft Defender SmartScreen.
Verify the published SHA-256 checksum before running the executable. Code
signing is a separate future decision and is not claimed by this project.

## Building from source

Contributors need the .NET 8 SDK pinned by `global.json`. Node.js 24 is needed
only to run the JavaScript unit tests for the HTML report.

```powershell
dotnet test RTTIDiffAnalyzer.sln -c Release
node --test tests-js/report.test.mjs
```

The production assembly boundaries are documented in
[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md). The portable release tooling is documented in
[docs/RELEASE-CHECKLIST.md](docs/RELEASE-CHECKLIST.md). The project is Copyright
© 2026 DShadow and distributed under the proprietary All Rights Reserved terms
in [LICENSE](LICENSE).

## Publication candidate

The local WPF release preparation produces exactly two public archives under
`artifacts/publication/1.0.0-wpf/`:

- `RTTI-Diff-Explorer-1.0.0-win-x64.zip` — self-contained Windows x64 runtime;
- `RTTI-Diff-Explorer-1.0.0-source.zip` — matching buildable source snapshot.

The source snapshot is published for transparency and independent inspection.
Its availability does not grant modification, redistribution, conversion,
monetisation, or other rights beyond the terms stated in [LICENSE](LICENSE).

Each archive has a sibling `.sha256` file. The runtime archive is verified
before and after promotion; the source archive is extracted and built from a
clean temporary directory. These are release-candidate artifacts until the
remaining manual WPF matrix and the public semantic-version decision are signed
off in [the release evidence](docs/qualification/wpf-release-evidence.md).

## Status

The comparison engine, WPF desktop GUI, reports, CLI, local MCP server, guided AI
connection, and release verifier are implemented. A public release candidate
has passed automated tests, real 2.31/2.5 dump qualification, and archive
verification. Publication still requires an approved semantic version and the
remaining manual GUI/MCP qualification recorded in the release checklist.

V1 deliberately does not edit RTTI dumps, jump into an external editor, infer
vanilla versus modded data, or prove game/runtime compatibility. Those ideas,
if retained, are V1.1-or-later work and require separate design and testing.
