# ArchiveSearch reference behavior — CP2.5 package

**Status:** Reference claims and CP2.5 activation outcome verified from supplied package files; implementation path is not yet mapped.

## Evidence inspected

The reference package is under `reference-cp25_game_version/CpuOptimizer2077/CpuOptimizer2077/`. Its README identifies CPU Optimizer 2077 1.2 and says optional fixes target Cyberpunk 2077 2.5 or 2.51. The package includes a compiled `CpuOptimizer2077.dll`, settings, log and README, but no implementation source or symbols were present in the inspected package.

## Reported behavior

The README describes ArchiveSearch as recording which files each archive contains, then skipping archives that cannot contain a requested file. It claims the winning mod does not change and that fewer than 32 archives see no change. Its author-reported 2,471-archive measurements are 337 to 6 microseconds to find a file and 9.3 to 0.2 seconds of processor work during save loading, with wall-clock save loading reported as 15.6 to 15.7 seconds. These are reference claims, not independently reproduced measurements.

The README says each fix checks for the exact code it replaces and is left out when a game update changes that code. In the supplied CP2.5 package, `CpuOptimizer2077_Fixes.ini` has `ArchiveSearch=1`, while `CpuOptimizer2077.log` records: “Fix, archive search: left out, this version of the game is different.” The setting therefore requests activation, but the log says the fix did not activate on this run. The log does not identify the changed instruction or explain why the check failed.

## Limits and next step

The behavior description supports an index/filtering hypothesis and a stated ordering invariant; it does not reveal the index key, construction point, invalidation, synchronization, fallback, or exact intercepted engine function. Searches for the literal symbol `ArchiveSearch` in both supplied CP2.5 and CP2.31 address maps returned zero matches. That absence does not prove that no related engine functions exist.

The next step is to identify the reference DLL's hook/call target and map candidate CP2.5 functions from its binary evidence, then independently trace CP2.31 candidates. No CP2.5 RVA or signature should be carried over as proof for CP2.31.
