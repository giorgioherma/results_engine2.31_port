# Build target — Cyberpunk 2077 2.31

- Runtime macro: `RED4EXT_V1_RUNTIME_VERSION_2_31`
- RED4ext.SDK commit: `ad7277714ad30d6885d7050c5ba24fa0102f6920`
- nlohmann/json commit: `db78ac1d7716f56fc9f1b030b715f872f93964e4`
- Premake: `5.0.0-beta1`
- Toolchain: Visual Studio 2022, Release x64

After checking out the external dependencies at the revisions above, open
PowerShell in the extracted `RED4.RTTIDumper-source` directory. Replace the
three angle-bracket placeholders with paths on your machine, then run:

```powershell
$premake = '<path-to-premake5.exe>'
$sdk = '<path-to-RED4ext.SDK>'
$json = '<path-to-nlohmann-json>'
$output = Join-Path (Get-Location) 'build'

Push-Location premake
& $premake '--runtime-target=cp2077_2_31' "--red4ext-sdk-root=$sdk" "--json-root=$json" "--output-root=$output" vs2022
& '<path-to-MSBuild.exe>' '.\project\RED4.RTTIDumper.sln' /m /t:Build /p:Configuration=Release /p:Platform=x64
Pop-Location
```

The resulting DLL is written below `build\release`. The historical
RED4ext.SDK submodule is not a build input.
