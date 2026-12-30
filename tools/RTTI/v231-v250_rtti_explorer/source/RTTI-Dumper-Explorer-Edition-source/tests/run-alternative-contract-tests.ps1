param(
    [string]$Case = 'Config'
)

$ErrorActionPreference = 'Stop'
$sourceRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$standaloneRoot = (Resolve-Path (Join-Path $sourceRoot '..\..')).Path
$dependenciesRoot = [IO.Path]::GetFullPath((Join-Path $standaloneRoot '..\Dependencies'))
$premake = Join-Path $dependenciesRoot 'Premake\5.0.0-beta1\premake5.exe'
$sdk = Join-Path $dependenciesRoot 'RED4ext.SDK'
$json = Join-Path $dependenciesRoot 'nlohmann-json'
$outputRoot = Join-Path ([IO.Path]::GetTempPath()) 'rtti-dumper-alternative-contract-tests'

$msbuildCandidates = @(
    'C:\Program Files\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\MSBuild.exe',
    'C:\Program Files\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\MSBuild.exe',
    'C:\Program Files\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\MSBuild.exe',
    'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\MSBuild.exe'
)
$msbuild = $msbuildCandidates | Where-Object { Test-Path -LiteralPath $_ -PathType Leaf } | Select-Object -First 1
if (-not (Test-Path -LiteralPath $premake -PathType Leaf)) { throw "Premake not found: $premake" }
if ([string]::IsNullOrWhiteSpace($msbuild)) { throw 'Visual Studio 2022 MSBuild was not found.' }

$premakeDirectory = Join-Path $sourceRoot 'premake'
Push-Location -LiteralPath $premakeDirectory
try {
    & $premake '--runtime-target=cp2077_2_50' "--red4ext-sdk-root=$sdk" "--json-root=$json" "--output-root=$outputRoot" 'vs2022' | Out-Host
    if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }
}
finally {
    Pop-Location
}

$testProject = Join-Path $sourceRoot 'premake\project\RTTI.Dumper.Alternative.ContractTests.vcxproj'
& $msbuild $testProject '/t:Build' '/p:Configuration=Release' '/p:Platform=x64' '/nologo' '/verbosity:minimal' | Out-Host
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$executable = Join-Path $outputRoot 'release\tests\RTTI.Dumper.Alternative.ContractTests.exe'
& $executable '--case' $Case
exit $LASTEXITCODE
