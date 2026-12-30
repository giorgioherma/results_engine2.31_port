# RED4.RTTIDumper — Cyberpunk 2077 2.31

This archive contains the version-locked `RED4.RTTIDumper-2.31.dll` for
**Cyberpunk 2077 2.31** and **RED4ext 1.30.0**. The qualified test bench was
the Steam release with runtime file version `3.0.80.51928`.

This is an **Unofficial port** of the tool created by Octavian Dima. It is not
affiliated with or endorsed by the original author, CD PROJEKT RED, or the
RED4ext project.

## Install and run

1. Install RED4ext 1.30.0 for Cyberpunk 2077 2.31.
2. Fully close the game before changing native plugins.
3. Remove every other `RED4.RTTIDumper*.dll` from `red4ext\plugins`.
4. Extract this ZIP into the Cyberpunk 2077 game root.
5. Confirm that only `red4ext\plugins\RED4.RTTIDumper-2.31.dll` was added.
6. Start the game once and allow the dump operation to finish.
7. Close the game normally and remove the dumper DLL.

## Runtime warning

Dumping tens of thousands of RTTI files is intensive. The game may become
temporarily unresponsive and the output can use hundreds of megabytes of disk
space. Generated dumps are not included. Verify the DLL with
`DLL-SHA256.txt`. Compatibility with other versions is not claimed.
