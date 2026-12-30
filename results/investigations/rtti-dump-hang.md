# CP2.31 RTTI dumper hang investigation

**Status:** Preliminary mechanism established; exact loaded dumper source and handle-to-path identity remain unverified.

## Scope and evidence boundary

The local input is `analysis/Cyberpunk2077.DMP` (11,546,004,710 bytes). It is a Windows x64 full-memory user minidump for a CP2.31 modded Cyberpunk process. CDB 10.0.28000.1839 opened it without changing it. The stream directory includes thread, thread-info, module, memory64, memory-info, system-info, miscellaneous, handle-data and handle-operation streams. The dump and raw debugger logs remain local.

The user-supplied `analysis/dumps/` tree and `analysis/dumps/dumps.zip` were checked as available export artifacts. The results below describe those artifacts; the dump does not establish that this directory is byte-for-byte the live process output directory.

## Verified snapshot findings

- The dump contains 94 threads. Thread ID 13472 (`0x34A0`, `RawTcpNetworkThread`) is in Winsock `select` through `mswsock`/`ws2_32`; its recorded CPU use is negligible. This is a network wait, but no stack or state links it to RTTI export progress. Treat it as incidental at this snapshot, not as the demonstrated cause.
- The game thread (thread ID `0xDAD4`) is blocked acquiring an SRW-backed mutex in `AppearanceRuntimePlugin` at module offset `+0x173792`. Its stack also contains frames in `RED4.RTTIDumper-2.31.dll`.
- Thread ID `0xD5E0` is inside `WriteFile`/`fflush` on an `AppearanceRuntimePlugin` path at offset `+0x17389A`. Disassembly shows the indirect call at `+0x173898`, followed by the lock-release call at `+0x17389E`. This thread is therefore the snapshot's lock holder while the flush call is pending. The buffer being written begins with the plugin's `[Mounts]` log text, not an RTTI export record.
- The two plugin paths use the same lock address in this process snapshot. Together, the waiter's lock-acquisition stack and the holder's pending synchronous flush support a lock-contention stall: the game/export path waits behind an `AppearanceRuntimePlugin` log write. A static dump cannot establish how long that write had been pending or whether it later returned.
- The handle-data stream exposes file handle records but not their object names. It cannot directly prove that a particular handle is `$LuaProxy$IScriptable.cs` or `cp77enums.cs`. The dump contains those path strings, and the supplied artifact tree contains both paths, but that is path/artifact correlation rather than a handle identity proof.
- The available `analysis/dumps/` JSON tree has 22,120 nonempty files, all parse as JSON. Its text tree has 22,120 nonempty files. After removing `.json`/`.txt` extensions, the relative path sets match exactly.
- The available C# tree has four nonempty files. `cp77enums.cs` (177 bytes) ends after the namespace and enum container opening. `$LuaProxy$IScriptable.cs` (214 bytes) ends after its class declaration opening. Both are incomplete. The two other C# files are 255 bytes each. `dumps.zip` passes its ZIP CRC check and contains the JSON and text trees plus only those two other C# files; it omits the two incomplete files.
- The owner additionally reported the archiver error for `dumps.zip`: it could not open exactly `$LuaProxy$IScriptable.cs` and `cp77enums.cs` because each was being used by another process. This matches the ZIP contents and incomplete workspace copies. It supports concurrent file ownership during packaging, likely while the C# writer still had them open. The error alone does not identify the process holding them or establish that ZIP packaging caused the game's stall.

## Source correlation and limits

The local RTTI Dumper Explorer Edition source is an available related implementation, not a proven match for the loaded module. Its build target is `RTTI.Dumper.Alternative-2.31.dll` (SHA-256 recorded in its local `BUILD-TARGET.md`), while the dump reports `RED4.RTTIDumper-2.31.dll`; their names and sizes differ, and the exact game installation is unavailable for binary comparison.

In that local source, the Full profile executes writers serially in this order: text, JSON, C#, NativeDB JSON, C++, RTTI index. Each `Dumper::Run` finishes by flushing its writer. The C# writer opens `cp77enums.cs` in `Write(Global&)`, emits per-class files, and closes the enum file only in `Flush()`. This is consistent with complete JSON/text exports and unfinished C# files. Because the loaded DLL is not matched to this source, this is supporting sequence evidence, not proof of the loaded binary's exact implementation.

## Mechanism assessment

**Supported mechanism:** the game/export execution is waiting on a shared `AppearanceRuntimePlugin` lock while another process thread is blocked in a synchronous flush of the plugin's mount log. The owner-reported archive error and ZIP contents separately support that the two C# files remained unavailable to the packager during this period. Together they fit an exporter that had not completed/closed those outputs while the game thread was stalled. They do not prove the archive process caused the in-game stall or that the pending log write would never return.

**Not established:** which process held the C# files during the reported archive failure; whether the pending file write is permanently blocked; what external filesystem/device condition holds it; which exact kernel file handle maps to the two requested C# path strings; whether the matching JSON/text artifacts were generated by this exact process; and whether the same lock path recurs in another capture. The C# output is visibly incomplete in the supplied tree; JSON and text are complete and internally path-consistent within that tree.

## Reproducibility and local evidence

The analysis used Windows Debugging Tools CDB (`10.0.28000.1839`) with local symbols only, the reusable parser `tools/RTTI/inspect_minidump.py`, and read-only inventory/JSON/ZIP checks over `analysis/dumps/`. Supporting raw thread and handle logs are retained under `analysis/` locally and are not published. No production code, game inputs, game installations or deployed files were modified.

## Next discriminating evidence

To move from a supported snapshot mechanism to a source-level confirmed failure, obtain the exact `RED4.RTTIDumper-2.31.dll` that was loaded (or its matching source/build symbols) and a second time-separated capture or file-I/O trace. A handle snapshot with object names would also be needed to map the two C# paths to kernel handles conclusively.
