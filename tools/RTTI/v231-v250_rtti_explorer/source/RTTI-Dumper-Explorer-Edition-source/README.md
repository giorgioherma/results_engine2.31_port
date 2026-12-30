# RTTI Dumper Alternative

RTTI Dumper Alternative exports Cyberpunk 2077 REDengine scripting RTTI for human inspection, automated comparison and tooling such as RTTI Diff Explorer.

## Profiles

- `Explorer` writes canonical JSON documents and `rtti-index.json` for fast navigation and comparison.
- `Full` also writes the legacy text, C#, NativeDB JSON and C++ families.

With `askProfileOnLaunch: true`, a native Windows chooser appears immediately before the dump. Closing it cancels without creating output. The selected profile is saved atomically as the next default. Set the option to `false` for unattended execution.

Completed runs are stored under `dumps/RTTIDumperAlternative/<target>/<run-id>/`. Only a final directory whose manifest and completion marker agree is authoritative.

## Build

The standalone build scripts pin the RED4ext SDK separately for Cyberpunk 2077 2.31 and 2.5. Dependencies remain external and are not copied into source or release payloads. Visual Studio 2022, Premake 5.0.0-beta1 and the dependency roots recorded by the standalone project are required.

The two runtime DLLs are intentionally separate: install only the artifact matching the exact game and RED4ext version documented in its package.
