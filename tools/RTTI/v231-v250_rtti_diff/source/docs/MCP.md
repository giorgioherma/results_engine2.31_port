# MCP integration

RTTI Diff Explorer includes a local Model Context Protocol server for Codex and
other MCP clients that support `stdio`. It works with any compatible RTTI dumps
registered in the Explorer library; it is not limited to Cyberpunk 2077 2.31 or
2.5. The desktop application and CLI remain fully usable without an AI agent.

## Security model

- Transport is local `stdio` only. The application does not start an HTTP
  listener, expose a port, upload data, or require an API token.
- The server receives opaque dump, report, job, and change identifiers. The
  read-only `list_allowed_folders` tool exposes only the exact roots already
  approved by the user; a known object revoked at runtime may expose only its
  minimal containing directory so the user can make an informed decision.
- Files are discovered only under the managed Dumps and Reports directories
  plus roots the user explicitly adds in Settings.
- Reparse points are rejected. Pages are bounded to 100 items.
- Source fragments are returned only after a directory/ZIP content fingerprint
  match. Each side is bounded to 32 KiB, absolute path-like text is redacted,
  and unavailable or ambiguous evidence is reported without guessed content.
- Write tools can create recognized report sets or bounded context packs under
  Reports. There is no deletion tool.
- Status detection and previews do not modify client configuration. The GUI
  requires confirmation immediately before connect, repair, or disconnect.

Treat every MCP client as software with the same local access as its user.
Review its tool requests and do not add a root containing unrelated private
files.

## Start the server directly

```powershell
.\RTTIDiffExplorer.Cli.exe mcp --stdio
```

Standard output is reserved for JSON-RPC. Diagnostics use standard error. The
process stops cleanly when the client closes standard input. Do not launch this
mode in a terminal for interactive use; an MCP client owns the stream.

## Connect Codex

The **AI Connection** page is the recommended setup. Select a scope, review the
exact target, executable, arguments, and allowed roots, then confirm. Restart
Codex or refresh its MCP servers after connecting.

Global user scope:

```powershell
codex mcp add rttiDiffExplorer -- "C:\Path\RTTIDiffExplorer.Cli.exe" mcp --stdio
codex mcp list --json
```

Disconnect global scope:

```powershell
codex mcp remove rttiDiffExplorer
```

Project scope uses one marked block in `<project>/.codex/config.toml`:

```toml
# BEGIN RTTI DIFF EXPLORER MANAGED MCP
[mcp_servers.rttiDiffExplorer]
command = "C:\\Path\\RTTIDiffExplorer.Cli.exe"
args = ["mcp", "--stdio"]
# END RTTI DIFF EXPLORER MANAGED MCP
```

Explorer backs up an existing project configuration before an atomic write,
preserves unrelated TOML, and refuses an ambiguous unmanaged table with the
same server name. Disconnect removes only the marked block. No configuration
is shipped in the release archive.

## Connect another MCP client

Use the copy buttons on **AI Connection** or adapt one of these vendor-neutral
examples. The executable path must be absolute.

```json
{
  "mcpServers": {
    "rttiDiffExplorer": {
      "command": "C:\\Path\\RTTIDiffExplorer.Cli.exe",
      "args": ["mcp", "--stdio"]
    }
  }
}
```

```toml
[mcp_servers.rttiDiffExplorer]
command = "C:\\Path\\RTTIDiffExplorer.Cli.exe"
args = ["mcp", "--stdio"]
```

Exact configuration locations and reload behavior belong to the selected
client. The exported snippets contain no token, secret, URL, or environment
credential.

After starting or refreshing the client, call `get_server_status`, then
`list_allowed_folders`. If required data is outside that list, the agent must
ask the user to add its containing directory through **Settings > Add allowed
folder...**. No MCP tool can grant or remove filesystem access.

## Tool contract

Contract version is `1.1`. Report schema, manifest schema, navigation schema,
context-pack schema, and compatibility
rule versions are returned by `get_server_status`.

| Tool | Kind | Purpose |
|---|---|---|
| `get_server_status` | Read | Return protocol and application schema versions. |
| `list_allowed_folders` | Read | List built-in and explicitly user-approved roots. |
| `list_dumps` | Read | Page through registered compatible dumps. |
| `validate_dump` | Read | Validate one dump and return identity/counts. |
| `list_reports` | Read | Page through report sets and integrity states. |
| `get_report_summary` | Read | Return compact totals and affected domains. |
| `search_changes` | Read | Search/filter a report, maximum 100 results per page. |
| `list_affected_owners` | Read | Page compact owner summaries with severity, kind, confidence, and factual-domain distributions. |
| `get_change_details` | Read | Return one factual delta and its evidence. |
| `get_entity_context` | Read | Return bounded changes related to one entity. |
| `get_source_fragments` | Read | Return bounded fingerprint-verified Old/New fragments or explicit unavailable states. |
| `compare_dumps` | Write | Start the single active comparison job. |
| `get_job_status` | Read | Poll progress and terminal job metadata. |
| `cancel_job` | Write | Request cooperative cancellation. |
| `export_context_pack` | Write | Create a bounded JSON context pack under Reports. |

`search_changes` accepts validated severity, RTTI-kind, change-kind, confidence,
and factual-domain filters. Supported domains are `Combat`, `Cyberware`,
`Player`, `UI`, `Vehicles`, and `Unknown`; unsupported values fail with
`INVALID_REQUEST`. `compare_dumps` accepts two IDs returned by `list_dumps`, an optional safe
output leaf name, selected formats, and an explicit overwrite flag. It never
accepts a destination path. `export_context_pack` accepts 1 to 100 stable
change IDs. Only one comparison job may be active per server process; job IDs
exist only for that process lifetime.

`get_source_fragments` accepts only an opaque report ID and stable change ID.
It returns `Exact`, `DocumentOnly`, `Ambiguous`, `MissingSide`, `SourceChanged`,
or `SourceUnavailable` independently for Old and New. Only `Exact` may contain
source text. Results never contain a physical source path, never modify a dump,
and never exceed the fragment bound. A changed or missing source is a normal,
truthful result rather than a request to search outside allowed roots.

## Efficient prompts for modders and agents

Start broad and request details only after filtering:

```text
Check the RTTI Diff Explorer server status, list the reports, and summarize the
latest valid report. Do not fetch individual changes yet.
```

```text
Search the selected report for Breaking vehicle-related changes. Return at most
25 results, then fetch details only for the three changes most relevant to my
mod.
```

```text
For the selected change, call get_source_fragments. Distinguish Exact from
DocumentOnly or unavailable states, quote only the bounded returned fragment,
and do not infer a filesystem path.
```

```text
List dumps and show their safe display names and fingerprints. Ask me before
starting a comparison or writing a context pack.
```

For reusable agent instructions, copy the path-free `AGENTS.md` snippet from
the AI Connection page.

## Troubleshooting

- **Codex unavailable:** ensure `codex` is installed and available in `PATH`,
  then reopen Explorer and run status again.
- **Configuration required:** connect from AI Connection or use the exact
  command above, then restart/refresh the client.
- **Existing entry differs:** inspect `codex mcp list --json`; disconnect the
  old `rttiDiffExplorer` entry before reconnecting.
- **Project entry refused:** remove or rename the unmanaged duplicate only
  after reviewing it. Explorer will not overwrite an ambiguous table.
- **No dumps/reports:** put compatible dumps in the managed Dumps directory,
  create a report, or explicitly add an allowed root in Settings.
- **Server health check fails:** run `RTTIDiffExplorer.Cli.exe --version`, verify
  the executable still exists, and check that security software did not block
  the unsigned binary.
- **Client hangs:** verify it launches the process with separate arguments
  `mcp` and `--stdio`, not as one combined argument.

The public package includes the pinned Model Context Protocol C# SDK license
and third-party inventory. See `THIRD-PARTY-NOTICES.md`.
