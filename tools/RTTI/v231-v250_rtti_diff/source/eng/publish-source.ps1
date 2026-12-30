param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version,
    [string]$OutputDirectory,
    [switch]$Overwrite
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) {
    $OutputDirectory = Join-Path $repositoryRoot 'dist'
}

function Write-Utf8NoBom {
    param([string]$Path, [string]$Content)
    [IO.File]::WriteAllText($Path, $Content, [Text.UTF8Encoding]::new($false))
}

function Get-Sha256 {
    param([string]$Path)
    (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function New-DeterministicSourceZip {
    param([string]$StagePath, [string]$ArchivePath)

    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [string[]]$entryNames = Get-ChildItem -LiteralPath $StagePath -Recurse -File | ForEach-Object {
        $_.FullName.Substring($StagePath.Length).TrimStart('\') -replace '\\', '/'
    }
    [Array]::Sort($entryNames, [StringComparer]::Ordinal)

    $archiveStream = [IO.File]::Open($ArchivePath, [IO.FileMode]::CreateNew)
    try {
        $zip = [IO.Compression.ZipArchive]::new(
            $archiveStream,
            [IO.Compression.ZipArchiveMode]::Create,
            $true)
        try {
            foreach ($entryName in $entryNames) {
                $entry = $zip.CreateEntry($entryName, [IO.Compression.CompressionLevel]::Optimal)
                $entry.LastWriteTime = [DateTimeOffset]::new(1980, 1, 1, 0, 0, 0, [TimeSpan]::Zero)
                $sourcePath = Join-Path $StagePath ($entryName -replace '/', '\')
                $inputStream = [IO.File]::OpenRead($sourcePath)
                $entryStream = $entry.Open()
                try { $inputStream.CopyTo($entryStream) }
                finally {
                    $entryStream.Dispose()
                    $inputStream.Dispose()
                }
            }
        }
        finally { $zip.Dispose() }
    }
    finally { $archiveStream.Dispose() }
}

$rootFiles = @(
    '.gitattributes',
    '.gitignore',
    'Directory.Build.props',
    'global.json',
    'LICENSE',
    'README.md',
    'RTTIDiffAnalyzer.sln',
    'THIRD-PARTY-NOTICES.md'
)
$sourceDirectories = @('src', 'tests', 'tests-js', 'schemas', 'eng', 'licenses', 'tools')
$publicDocs = @(
    'docs\ARCHITECTURE.md',
    'docs\CLI.md',
    'docs\MCP.md',
    'docs\RELEASE-CHECKLIST.md',
    'docs\qualification\wpf-ui-manual-checklist.md',
    'docs\qualification\wpf-release-evidence.md'
)

$relativeFiles = [Collections.Generic.List[string]]::new()
foreach ($relativePath in $rootFiles + $publicDocs) {
    $path = Join-Path $repositoryRoot $relativePath
    if (Test-Path -LiteralPath $path -PathType Leaf) { $relativeFiles.Add($relativePath) }
}
foreach ($directory in $sourceDirectories) {
    $root = Join-Path $repositoryRoot $directory
    if (-not (Test-Path -LiteralPath $root -PathType Container)) { continue }
    foreach ($file in Get-ChildItem -LiteralPath $root -Recurse -File) {
        $relativePath = $file.FullName.Substring($repositoryRoot.Length).TrimStart('\')
        if ($relativePath -match '(^|\\)(bin|obj|TestResults|coverage)(\\|$)' -or
            $relativePath -match '\.(user|suo|coverage)$') {
            continue
        }
        $relativeFiles.Add($relativePath)
    }
}

$required = @(
    '.gitattributes',
    'README.md',
    'LICENSE',
    'THIRD-PARTY-NOTICES.md',
    'global.json',
    'RTTIDiffAnalyzer.sln',
    'docs\ARCHITECTURE.md',
    'src\RttiDiffExplorer.Desktop.Wpf\RttiDiffExplorer.Desktop.Wpf.csproj',
    'src\RttiDiffExplorer.Desktop.Wpf\Program.cs',
    'src\RttiDiffExplorer.Design.Wpf\RttiDiffExplorer.Design.Wpf.csproj',
    'src\RttiDiffAnalyzer.Cli\RttiDiffAnalyzer.Cli.csproj',
    'src\RttiDiffAnalyzer.Cli\Program.cs',
    'tests\RttiDiffExplorer.Wpf.Tests\RttiDiffExplorer.Wpf.Tests.csproj',
    'eng\publish-source.ps1'
)
foreach ($relativePath in $required) {
    if ($relativeFiles -notcontains $relativePath) { throw "Required source file is missing: $relativePath" }
}

$actualProfile = [Environment]::GetFolderPath('UserProfile')
$textExtensions = @('.cs', '.csproj', '.json', '.md', '.mjs', '.props', '.ps1', '.sln', '.txt', '.xaml')
foreach ($relativePath in $relativeFiles) {
    $path = Join-Path $repositoryRoot $relativePath
    if ($textExtensions -notcontains [IO.Path]::GetExtension($path)) { continue }
    $content = Get-Content -LiteralPath $path -Raw
    if (-not [string]::IsNullOrWhiteSpace($actualProfile) -and
        $content.IndexOf($actualProfile, [StringComparison]::OrdinalIgnoreCase) -ge 0) {
        throw "Actual user profile path found in source input: $relativePath"
    }
    if ($content -match '(?i)Authorization:\s*Bearer\s+[A-Za-z0-9._-]{16,}') {
        throw "Bearer credential pattern found in source input: $relativePath"
    }
}

$resolvedOutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
$archiveName = "RTTI-Diff-Explorer-$Version-source.zip"
$checksumName = "$archiveName.sha256"
$finalArchive = Join-Path $resolvedOutputDirectory $archiveName
$finalChecksum = Join-Path $resolvedOutputDirectory $checksumName
if (-not $Overwrite -and ((Test-Path -LiteralPath $finalArchive) -or (Test-Path -LiteralPath $finalChecksum))) {
    throw 'Source release output already exists. Use -Overwrite to replace the same version deliberately.'
}

$temporaryRoot = Join-Path ([IO.Path]::GetTempPath()) ('rtti-diff-source-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temporaryRoot | Out-Null
try {
    $stageRoot = Join-Path $temporaryRoot 'stage'
    New-Item -ItemType Directory -Path $stageRoot | Out-Null
    foreach ($relativePath in $relativeFiles | Sort-Object -Unique) {
        $source = Join-Path $repositoryRoot $relativePath
        $destination = Join-Path $stageRoot $relativePath
        New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
        Copy-Item -LiteralPath $source -Destination $destination
    }

    $candidateArchive = Join-Path $temporaryRoot $archiveName
    New-DeterministicSourceZip -StagePath $stageRoot -ArchivePath $candidateArchive
    $hash = Get-Sha256 $candidateArchive
    $candidateChecksum = Join-Path $temporaryRoot $checksumName
    Write-Utf8NoBom $candidateChecksum "$hash  $archiveName`n"

    New-Item -ItemType Directory -Path $resolvedOutputDirectory -Force | Out-Null
    if ($Overwrite) {
        if (Test-Path -LiteralPath $finalArchive) { Remove-Item -LiteralPath $finalArchive -Force }
        if (Test-Path -LiteralPath $finalChecksum) { Remove-Item -LiteralPath $finalChecksum -Force }
    }
    Move-Item -LiteralPath $candidateArchive -Destination $finalArchive
    Move-Item -LiteralPath $candidateChecksum -Destination $finalChecksum

    Write-Host "Source archive: $finalArchive"
    Write-Host "SHA-256: $hash"
}
finally {
    $resolvedTemporary = [IO.Path]::GetFullPath($temporaryRoot)
    $systemTemporary = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if (-not $resolvedTemporary.StartsWith($systemTemporary, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Unsafe source publisher cleanup path.'
    }
    if (Test-Path -LiteralPath $resolvedTemporary) {
        Remove-Item -LiteralPath $resolvedTemporary -Recurse -Force
    }
}
