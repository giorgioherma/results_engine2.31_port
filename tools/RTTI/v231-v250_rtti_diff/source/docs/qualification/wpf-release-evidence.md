# RTTI Diff Explorer 1.0.0 WPF release evidence

Status: **automated qualification passed; themed removal manually qualified;
broader manual WPF sign-off pending**.

This record is intentionally explicit about unavailable evidence. It does not
treat an automated layout test as a visible Windows interaction, and it does
not treat a CLI comparison as proof that every WPF interaction was exercised.

## Candidate

- Date: 2026-11-02
- Platform: Windows 10 22H2 x64, build 19045
- Qualification lineage base: `ef24c4d`
- Candidate version: `1.0.0` (public version owner approval still pending)
- Desktop stack: WPF only; automated source and assembly gates detect WinForms
- Runtime: self-contained, single-file, untrimmed, `win-x64`
- Game/runtime interaction: **NOT TESTED**; the Explorer does not launch or
  modify Cyberpunk 2077

## Automated gates

- .NET solution: 567 passed, 1 environment-dependent reparse-point test
  skipped, 0 failed
- WPF suite: 111 passed, 0 failed
- HTML report JavaScript: 31 passed, 0 failed
- Runtime package verifier: passed before and after promotion with the canonical
  15-tool MCP contract, extraction, separate GUI/CLI hosts, comparison, schema,
  privacy, PE-subsystem, and checksum smokes
- Source package test: passed from a clean extracted flat-root archive
- Extracted source build: passed, 0 warnings, 0 errors
- MCP stdio integration: initialized as `rtti-diff-explorer`, exactly 15 tools,
  live add/revoke refresh passed, `list_allowed_folders` and
  `get_source_fragments` present, domain-filtered search and
  `list_affected_owners` present, stdout JSON-only, clean EOF exit
- Desktop/CLI isolation: `RTTIDiffExplorer.exe` is a Windows GUI executable;
  `RTTIDiffExplorer.Cli.exe` is the console/automation/MCP executable; neither
  host redirects into the other
- Current Release GUI interaction: **PASS for the themed report-removal
  workflow** through owner-operated visible qualification. Computer Use still
  returned `native pipe is unavailable`, so the broader interaction matrix was
  not silently promoted to passed.

## Themed report-removal qualification

On 2026-11-02, the owner visibly qualified the Release WPF build with the
disposable managed report `safe-removal-dialog-test-20261102`.

- The custom owned amethyst confirmation was accepted visually.
- The exact report identity and managed folder path were presented before any
  action.
- Cancel, Escape, title-bar close, and affirmative-only semantics are pinned by
  the focused WPF dialog tests.
- The explicit **Move to Recycle Bin** flow completed; the disposable report
  was absent from the managed Reports root afterward.
- Reports and Dashboard refresh behavior remains covered by the existing
  presenter/view-model tests and the previously completed visible removal test.
- No permanent-delete path was introduced.

## Approved real-data comparison

Inputs were the previously approved RTTI Dumper Alternative ZIP captures for
Cyberpunk 2077 2.31 and 2.5. Their physical machine paths are deliberately not
copied into this public evidence document.

- Total changes: 19,009
- Breaking: 1,878
- Review required: 1,350
- Compatible: 369
- Informational: 15,412
- Stable change-ID set: identical to the previous qualified V1 comparison
- Source metadata: unchanged before/after
- Source copies in output: none
- Standalone HTML remote assets: none
- Qualification consistency gate: passed
- Native WPF real-data interaction: **PENDING** because Computer Use was
  unavailable; no false parity claim is made
- Exact/unavailable source-evidence interaction: **PENDING MANUAL CHECK**

The detailed local qualification output is stored under
`artifacts/qualification/2026-11-01-wpf-release-real-2.31-to-2.5/`. It is not
part of the public source archive because it contains machine-local input paths.

## Publication archives

Local output directory: `artifacts/release-candidate/safe-report-removal/`.

- `RTTI-Diff-Explorer-1.0.0-win-x64.zip`
- `RTTI-Diff-Explorer-1.0.0-source.zip`

The exact release hashes are recorded in the sibling `.sha256` files rather
than embedded here, avoiding a circular archive hash. Both archives have a flat
root. The runtime contains both documented executables and public
documentation; the source snapshot builds successfully after clean extraction.

## Manual disposition

Computer Use could not connect to the Windows native helper and returned
`native pipe is unavailable` again on 2026-11-02. The custom report-removal
dialog was nevertheless qualified directly by the owner. Other unchecked items
in `wpf-ui-manual-checklist.md` remain pending, including the complete
drag/resize/Snap matrix, multi-DPI inspection, full keyboard traversal, all six
pages, real-data WPF comparison, Old/New workspace states, and Windows 11
DWM/Snap Layout behavior.

An independent read-only final code review completed on 2026-11-02. Its five
Important findings were reproduced with focused failing tests and resolved in
one fix pass; the complete Release suite then passed with the counts above.
Three Minor findings remain explicitly deferred in the implementation ledger.

**Publication decision: HOLD** until the applicable manual items are completed
or consciously waived and the owner approves the public semantic version. The
automated artifacts are valid release candidates, not a substitute for those
sign-offs.
