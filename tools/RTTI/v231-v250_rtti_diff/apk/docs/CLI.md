# CLI reference

## Commands

```text
RTTIDiffExplorer.Cli.exe compare --old <path> --new <path> --output <directory> [options]
RTTIDiffExplorer.Cli.exe context --report <directory> --change <stable-id> --output <file>
RTTIDiffExplorer.Cli.exe mcp --stdio
RTTIDiffExplorer.Cli.exe --help
RTTIDiffExplorer.Cli.exe --version
RTTIDiffExplorer.Cli.exe --guided
```

The WPF desktop GUI is launched separately with `RTTIDiffExplorer.exe`. Use
`--guided` to start the console prompt workflow. If stdin or stdout
is redirected, no arguments prints usage to stderr and returns exit `2` without
reading stdin.

`mcp --stdio` is an exact client-owned transport mode. It reserves stdout for
JSON-RPC, sends diagnostics to stderr, opens no network listener, and exits at
stdin EOF. Human-facing setup and the 15-tool contract 1.1 are documented in
[MCP.md](MCP.md).

## Compare options

| Option | Meaning |
|---|---|
| `--old <path>` | Required old RTTI Dumper directory or ZIP. |
| `--new <path>` | Required new RTTI Dumper directory or ZIP. |
| `--old-label <label>` | Optional user-declared old game/build label. |
| `--new-label <label>` | Optional user-declared new game/build label. |
| `--output <directory>` | Required new report-set directory. |
| `--format all\|json\|markdown\|html` | Selected report(s); default `all`. The manifest is always written. |
| `--open` | Open HTML after successful publication; requires `html` or `all`. |
| `--fail-on-breaking` | Return exit `10` when at least one `Breaking` change exists. |
| `--overwrite` | Replace only a recognized RTTI Diff Explorer report set. |
| `--help` | Print usage. |
| `--version` | Print the executable semantic version. |
| `--guided` | Start the interactive console prompt workflow; cannot be combined with other arguments. |

Required path values must not be blank. The output must not be equal to, inside,
or an ancestor of either input. `--overwrite` refuses arbitrary directories and
accepts only a directory containing a valid RTTI Diff Explorer manifest. Legacy
RTTI Diff Analyzer manifests remain recognized for overwrite compatibility.

## Exit codes

| Code | Name | Meaning |
|---:|---|---|
| `0` | `Success` | Comparison and publication succeeded, or guided mode was declined. |
| `2` | `UsageError` | Invalid command/options or non-interactive invocation without arguments. |
| `3` | `InputError` | Dump missing, inaccessible, unsafe, or incompatible with the adapter schema. |
| `4` | `OutputError` | Output unsafe, inaccessible, already present, or not replaceable. |
| `5` | `InternalError` | Unexpected application failure. |
| `10` | `BreakingChangesDetected` | Successful run with breaking changes and `--fail-on-breaking`. |
| `130` | `Cancelled` | Cooperative Ctrl+C cancellation. |

Progress and diagnostics go to stderr. A successful comparison writes one
compact JSON summary to stdout, for example:

```json
{"total":7,"breaking":7,"reviewRequired":0,"compatible":0,"informational":0,"output":"C:\\Reports\\2.31-to-2.5","exitCode":0}
```

Failure exits do not emit a success summary. Failure to launch the browser for
`--open` is a warning: published reports and the comparison exit policy remain
valid.

## Automation example

```powershell
$summary = .\RTTIDiffExplorer.Cli.exe compare `
  --old "C:\Dumps\2.31" `
  --new "C:\Dumps\2.5.zip" `
  --output "C:\Reports\2.31-to-2.5" `
  --format json `
  --fail-on-breaking | ConvertFrom-Json

$exit = $LASTEXITCODE
if ($exit -notin 0, 10) { throw "RTTI comparison failed with exit $exit" }
```

Labels improve report readability but are not authenticated or inferred from
dump contents. Four public V1 schemas are packaged under `schemas/`:

- `rtti-diff-report.schema.json` for the canonical comparison;
- `rtti-diff-manifest.schema.json` for source identities and artifact hashes;
- `rtti-diff-navigation.schema.json` for evidence-backed domain annotations;
- `rtti-context-pack.schema.json` for bounded focused exports.

They are the stable validation surfaces for V1. A schema match does not prove
ABI, behavioral, native-hook, or game/runtime compatibility.

## Context packs for agents and focused review

```text
RTTIDiffExplorer.Cli.exe context --report <directory> --change <stable-id> --output <file>
```

The command reads a valid report set and exports one deterministic JSON context
pack for the selected stable change ID. The output is refused if it already
exists or is located inside the report directory. Invalid reports and unknown
change IDs return `InputError`; unsafe or unwritable destinations return
`OutputError`.

Context schema `1.0` includes tool, report, rule-pack and navigation versions,
the selected canonical change, explainable domain evidence, and explicit
source-fragment availability. Canonical reports do not contain raw dump source,
so this report-only CLI command marks Old/New fragments unavailable instead of
guessing. Use the native Old/New workspace or MCP `get_source_fragments` when
the original directory/ZIP is still available and fingerprint verified.
Packs are limited to 100 changes through the core API, 32 KiB per supplied
fragment, and 1 MiB serialized. The CLI selects one change per invocation and
never embeds a complete RTTI dump or absolute source path.

V1 is read only with respect to source dumps. It does not edit RTTI, launch an
external editor at a line, infer vanilla/modded origin, or claim runtime
compatibility. Those capabilities are not part of the CLI contract.
