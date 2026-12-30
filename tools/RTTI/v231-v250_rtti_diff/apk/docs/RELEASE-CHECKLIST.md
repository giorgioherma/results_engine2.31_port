# Release checklist

## Mandatory owner decisions

- [x] Project terms: Copyright © 2026 DShadow, All Rights Reserved, with the
  approved restrictive permissions in root `LICENSE`.
- [ ] Approve the first public semantic version.
- [x] Publication channel: Nexus Mods.
- [x] Executable names: GUI `RTTIDiffExplorer.exe`; CLI/MCP `RTTIDiffExplorer.Cli.exe`.
- [x] Archive pattern: `RTTI-Diff-Explorer-<version>-win-x64.zip`.
- [x] CLI option names and numeric exit codes are frozen for V1.

## Automated qualification

- [x] `dotnet test RTTIDiffAnalyzer.sln -c Release` passes with zero warnings.
- [x] `node --test tests-js/report.test.mjs` passes on Node.js 24.
- [x] `eng/verify-release.tests.ps1` passes all verifier contracts.
- [x] Extracted-package MCP smoke initializes over `stdio`, lists exactly 15 tools
  including `list_allowed_folders` and `get_source_fragments`, reports contract 1.1, keeps stdout
  JSON-only, and exits cleanly at stdin EOF.
- [x] Release archive includes `docs/MCP.md` and
  `licenses/mcp/Apache-2.0.txt`, but no `.codex/config.toml`, settings, logs,
  dumps, reports, HTTP configuration, token, or secret.
- [x] `eng/qualify-real-dumps.ps1` completes with explicit read-only 2.31 and
  2.5 dump paths; no dump is copied.
- [x] Qualification evidence records counts, fingerprints, elapsed time, peak
  memory, output sizes, exit code, report consistency, observed source-evidence
  states, unchanged source metadata, and zero source copies in output.
- [x] All four public schemas validate generated artifacts with the owned
  fail-closed validator: `schemas/rtti-diff-report.schema.json`,
  `schemas/rtti-diff-manifest.schema.json`,
  `schemas/rtti-diff-navigation.schema.json`, and
  `schemas/rtti-context-pack.schema.json`.
- [x] Game/runtime testing is recorded as `NOT TESTED`; this tool neither
  launches nor modifies Cyberpunk 2077.

## Manual HTML qualification

- [ ] Open the real `file://` HTML report after explicit GUI approval.
- [ ] Verify search and combined filters.
- [ ] Verify grouped and flat views, sorting, expansion, and large sections.
- [ ] Verify entity/change inspectors, internal links, Back/Forward, and reload.
- [ ] Verify ultrawide layout, URL deep links, selected-row visibility, delta
  emphasis, disabled actions, and keyboard navigation.
- [ ] Confirm the compatibility disclaimer is visible.
- [ ] Record browser name/version and result in qualification evidence.

## Manual Windows GUI qualification

- [x] Qualify **Reports -> Remove** with a disposable managed report: themed
  owned confirmation, exact name/path, safe cancellation, Recycle Bin-only
  removal, and immediate Reports/Dashboard refresh.
- [ ] Confirm the production assemblies contain no WinForms reference and the
  package exposes only the WPF desktop GUI.
- [ ] Double-click opens one WPF window without leaving an owned console visible.
- [ ] Managed Dumps and Reports actions open the exact resolved folders.
- [ ] Refresh, directory/ZIP browse, replace, clear, swap, invalid diagnostics,
  comparison, cancellation, stale-selection cancellation, and HTML opening work.
- [ ] WPF Old/New evidence has directory/ZIP parity; Exact and DocumentOnly
  navigate truthfully; mismatch, ambiguous, missing-side, changed, and unavailable
  states never claim a false line.
- [ ] Capture and review UI screenshots at 100%, 150%, and 200% DPI; keyboard-only
  operation, drag/resize/snap/window buttons, owned-dialog drag, normal/high
  contrast, empty/disabled states, and a small window remain usable.
- [ ] PowerShell CLI remains blocking and preserves stdout, stderr, and exit codes.

## Manual MCP qualification

- [ ] From a clean Codex test configuration, status detection changes no file.
- [ ] Global connect shows the exact preview, requires confirmation, appears in
  `codex mcp list --json`, and exposes the 15 expected tools after restart.
- [ ] Call status/list/validate/summary/search/detail/entity-context tools.
- [ ] Call `get_source_fragments` for an Exact directory side, an Exact ZIP side,
  and unavailable/mismatch/ambiguous cases; confirm 32 KiB bounds, no physical
  paths, no complete dump, and truthful per-side states.
- [ ] Start a synthetic or approved comparison job, poll it, and qualify
  cancellation without using private dump content as evidence.
- [ ] Export one bounded context pack under Reports.
- [ ] Reconnect is idempotent; repair removes/recreates only the managed entry;
  disconnect preserves unrelated user configuration.
- [ ] Project scope backs up and preserves unrelated TOML, and removes only its
  marked block on disconnect.
- [ ] One generic MCP client initializes with the exported `stdio`
  configuration and runs status/list without Codex-specific behavior.
- [ ] While that client stays connected, add then remove one custom folder;
  verify `list_allowed_folders` and discovery refresh immediately, revoked
  known IDs return actionable denial, and no permission-mutation tool exists.
- [ ] Record client versions, executable SHA-256, scope, calls, timings,
  approvals, failures, fixes, and privacy checks in qualification evidence.

## Release construction

- [x] Repository `LICENSE` exists, is non-empty, and is explicitly approved.
- [x] Candidate version `1.0.0` matches `RTTIDiffExplorer.Cli.exe --version`.
- [x] Installed .NET license/notices match repository copies and recorded hashes.
- [x] MCP SDK 2.3.0 evidence and Apache-2.0 license hash match the packaged file.
- [x] Run `eng/publish-win-x64.ps1 -Version 1.0.0`.
- [x] Publisher creates Release `win-x64`, self-contained, single-file,
  non-trimmed GUI and CLI executables with verified Windows/console subsystems.
- [x] Pre-promotion and post-promotion verification both pass.
- [x] ZIP has no nested root, dumps, reports, symbols, remote assets, or
  unexpected files.
- [x] ZIP contains the report, manifest, navigation, and context-pack schemas;
  contains no former `RTTIDiffAnalyzer.exe`, test output, or machine-absolute
  evidence path.
- [x] Independently compare the published `.sha256` value.
- [x] Test extraction and `--help` on a clean Windows x64 environment.
- [x] Document that the unsigned executable may trigger SmartScreen.

## Source archive construction

- [x] Run `eng/publish-source.ps1 -Version 1.0.0`.
- [x] Source ZIP has a flat root and contains README, license, provenance,
  build instructions, WPF sources, tests, schemas, and packaging scripts.
- [x] Source ZIP contains no `.git`, `.superpowers`, artifacts, dumps, reports,
  caches, build output, secrets, or actual user-profile path.
- [x] Extract the source ZIP to a clean temporary directory and build the
  complete solution in Release with zero warnings.

## Final review

- [x] Complete an independent final code review; reproduce and resolve every
  Critical/Important finding with focused tests before the final suite.
