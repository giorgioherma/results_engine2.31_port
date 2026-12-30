# Architecture

RTTI Diff Explorer ships two isolated Windows executables:

- `RTTIDiffExplorer.exe`, a Windows-subsystem WPF desktop host with no console allocation;
- `RTTIDiffExplorer.Cli.exe`, a console-subsystem host for deterministic CLI commands and local MCP over client-owned `stdio`.

## Assembly boundaries

- `RttiDiffAnalyzer.Core` owns parsing, comparison, classification, reports,
  schemas, and source-evidence primitives. It has no desktop framework
  dependency.
- `RttiDiffAnalyzer.Application` owns presenters, use-case orchestration,
  settings, discovery, shell contracts, and AI connection services. It has no
  WPF or WinForms dependency.
- `RttiDiffExplorer.Design.Wpf` owns the reusable amethyst WPF resource system.
- `RttiDiffExplorer.Desktop.Wpf` owns all graphical views, dialogs, window
  chrome, accessibility metadata, and view models.
- `RttiDiffAnalyzer.Cli` hosts only CLI/MCP adapters and does not reference WPF.

WinForms is not a supported or referenced production presentation stack. The
automated `NoWinFormsDependencyTests` gate checks both compiled assembly
references and production source usage.

## Compatibility contracts

The CLI option names, numeric exit codes, report schemas, and canonical 15-tool
MCP contract remain independent of the desktop presentation layer. UI changes
must not rename canonical severities, change IDs, JSON fields, or MCP tools.

RTTI dumps remain read only. Source navigation uses fingerprint-verified,
bounded fragments and never turns the Explorer into an RTTI editor.
