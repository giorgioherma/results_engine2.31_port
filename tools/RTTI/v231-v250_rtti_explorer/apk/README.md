# RTTI Dumper Explorer Edition 1.0.0 — Cyberpunk 2077 2.31

Install the archive at the Cyberpunk 2077 game root. It places the target-specific DLL and `RTTIDumperAlternative.json` in `red4ext/plugins`.

The installed DLL, plugin and configuration retain their internal Alternative names for compatibility with the qualified artifact and existing installations.

Before each dump, a native window offers `Explorer` (JSON and index only) or `Full` (legacy text, JSON, C#, NativeDB JSON and C++ outputs plus the index and manifests). Closing the window cancels cleanly before any dump is created. The last selected profile is saved as the next default.

For unattended use, set `askProfileOnLaunch` to `false` in `RTTIDumperAlternative.json`; the saved `profile` is then used directly.

Outputs are created under `<Cyberpunk 2077 game root>/dumps/RTTIDumperAlternative/<target>/<run-id>/`. A run is authoritative only when the final directory, complete manifest and completion marker agree.

Requires Cyberpunk 2077 2.31 and RED4ext 1.30.0. This build is not compatible with 2.5.
