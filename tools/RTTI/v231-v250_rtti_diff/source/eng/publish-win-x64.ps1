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
    [System.IO.File]::WriteAllText($Path, $Content, [System.Text.UTF8Encoding]::new($false))
}

function Get-Sha256 {
    param([string]$Path)
    (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function New-DeterministicZip {
    param([string]$StagePath, [string]$ArchivePath)
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [string[]]$entryNames = Get-ChildItem -LiteralPath $StagePath -Recurse -File | ForEach-Object {
        $_.FullName.Substring($StagePath.Length).TrimStart('\') -replace '\\', '/'
    }
    [Array]::Sort($entryNames, [System.StringComparer]::Ordinal)
    $archiveStream = [System.IO.File]::Open($ArchivePath, [System.IO.FileMode]::CreateNew)
    try {
        $zip = [System.IO.Compression.ZipArchive]::new(
            $archiveStream,
            [System.IO.Compression.ZipArchiveMode]::Create,
            $true)
        try {
            foreach ($entryName in $entryNames) {
                $entry = $zip.CreateEntry($entryName, [System.IO.Compression.CompressionLevel]::Optimal)
                $entry.LastWriteTime = [System.DateTimeOffset]::new(1980, 1, 1, 0, 0, 0, [System.TimeSpan]::Zero)
                $sourcePath = Join-Path $StagePath ($entryName -replace '/', '\')
                $inputStream = [System.IO.File]::OpenRead($sourcePath)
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

$publicSchemaFiles = @(
    'schemas\rtti-diff-report.schema.json',
    'schemas\rtti-diff-manifest.schema.json',
    'schemas\rtti-diff-navigation.schema.json',
    'schemas\rtti-context-pack.schema.json'
)

$requiredRepositoryFiles = @(
    'README.md',
    'THIRD-PARTY-NOTICES.md',
    'LICENSE',
    'docs\CLI.md',
    'docs\MCP.md',
    'docs\ARCHITECTURE.md',
    'docs\RELEASE-CHECKLIST.md',
    'docs\qualification\wpf-ui-manual-checklist.md',
    'docs\qualification\wpf-release-evidence.md',
    'licenses\dotnet\LICENSE.txt',
    'licenses\dotnet\ThirdPartyNotices.txt',
    'licenses\mcp\Apache-2.0.txt'
) + $publicSchemaFiles
foreach ($relativePath in $requiredRepositoryFiles) {
    $path = Join-Path $repositoryRoot $relativePath
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Release gate: required file is missing: $relativePath"
    }
    if ((Get-Item -LiteralPath $path).Length -eq 0) {
        throw "Release gate: required file is empty: $relativePath"
    }
}

$installedDotnetRoot = Split-Path -Parent (Get-Command dotnet -ErrorAction Stop).Source
$installedLicense = Join-Path $installedDotnetRoot 'LICENSE.txt'
$installedNotices = Join-Path $installedDotnetRoot 'ThirdPartyNotices.txt'
$repositoryLicense = Join-Path $repositoryRoot 'licenses\dotnet\LICENSE.txt'
$repositoryNotices = Join-Path $repositoryRoot 'licenses\dotnet\ThirdPartyNotices.txt'
if ((Get-Sha256 $installedLicense) -ne (Get-Sha256 $repositoryLicense)) {
    throw 'Repository .NET LICENSE.txt does not match the installed distribution.'
}
if ((Get-Sha256 $installedNotices) -ne (Get-Sha256 $repositoryNotices)) {
    throw 'Repository .NET ThirdPartyNotices.txt does not match the installed distribution.'
}

$archiveName = "RTTI-Diff-Explorer-$Version-win-x64.zip"
$checksumName = "$archiveName.sha256"
$resolvedOutputDirectory = [System.IO.Path]::GetFullPath($OutputDirectory)
$finalArchive = Join-Path $resolvedOutputDirectory $archiveName
$finalChecksum = Join-Path $resolvedOutputDirectory $checksumName
if (-not $Overwrite -and ((Test-Path -LiteralPath $finalArchive) -or (Test-Path -LiteralPath $finalChecksum))) {
    throw 'Release output already exists. Use -Overwrite to replace the same version deliberately.'
}

$temporaryRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('rtti-diff-publish-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temporaryRoot | Out-Null
try {
    $guiPublishRoot = Join-Path $temporaryRoot 'publish-gui'
    $cliPublishRoot = Join-Path $temporaryRoot 'publish-cli'
    $stageRoot = Join-Path $temporaryRoot 'stage'
    New-Item -ItemType Directory -Path (Join-Path $stageRoot 'docs') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $stageRoot 'docs\qualification') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $stageRoot 'licenses\dotnet') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $stageRoot 'licenses\mcp') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $stageRoot 'schemas') -Force | Out-Null

    $guiProjectPath = Join-Path $repositoryRoot 'src\RttiDiffExplorer.Desktop.Wpf\RttiDiffExplorer.Desktop.Wpf.csproj'
    $cliProjectPath = Join-Path $repositoryRoot 'src\RttiDiffAnalyzer.Cli\RttiDiffAnalyzer.Cli.csproj'
    & dotnet publish $guiProjectPath -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false `
        -p:DebugType=None -p:DebugSymbols=false -p:Version=$Version `
        --output $guiPublishRoot --nologo
    if ($LASTEXITCODE -ne 0) { throw "GUI dotnet publish failed with exit $LASTEXITCODE." }
    & dotnet publish $cliProjectPath -c Release -r win-x64 --self-contained true `
        -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishTrimmed=false `
        -p:DebugType=None -p:DebugSymbols=false -p:Version=$Version `
        --output $cliPublishRoot --nologo
    if ($LASTEXITCODE -ne 0) { throw "CLI dotnet publish failed with exit $LASTEXITCODE." }

    $publishedGuiExecutable = Join-Path $guiPublishRoot 'RTTIDiffExplorer.exe'
    $publishedCliExecutable = Join-Path $cliPublishRoot 'RTTIDiffExplorer.Cli.exe'
    if (-not (Test-Path -LiteralPath $publishedGuiExecutable -PathType Leaf) -or
        -not (Test-Path -LiteralPath $publishedCliExecutable -PathType Leaf)) {
        throw 'Both self-contained single-file executables were not produced.'
    }
    $reportedVersion = (& $publishedCliExecutable --version | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $reportedVersion -ne $Version) {
        throw "Published executable reports '$reportedVersion' instead of '$Version'."
    }

    Copy-Item -LiteralPath $publishedGuiExecutable -Destination (Join-Path $stageRoot 'RTTIDiffExplorer.exe')
    Copy-Item -LiteralPath $publishedCliExecutable -Destination (Join-Path $stageRoot 'RTTIDiffExplorer.Cli.exe')
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'README.md') -Destination (Join-Path $stageRoot 'README.md')
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'THIRD-PARTY-NOTICES.md') -Destination (Join-Path $stageRoot 'THIRD-PARTY-NOTICES.md')
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'LICENSE') -Destination (Join-Path $stageRoot 'LICENSE')
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'docs\CLI.md') -Destination (Join-Path $stageRoot 'docs\CLI.md')
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'docs\MCP.md') -Destination (Join-Path $stageRoot 'docs\MCP.md')
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'docs\ARCHITECTURE.md') -Destination (Join-Path $stageRoot 'docs\ARCHITECTURE.md')
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'docs\RELEASE-CHECKLIST.md') -Destination (Join-Path $stageRoot 'docs\RELEASE-CHECKLIST.md')
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'docs\qualification\wpf-ui-manual-checklist.md') -Destination (Join-Path $stageRoot 'docs\qualification\wpf-ui-manual-checklist.md')
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'docs\qualification\wpf-release-evidence.md') -Destination (Join-Path $stageRoot 'docs\qualification\wpf-release-evidence.md')
    foreach ($relativePath in $publicSchemaFiles) {
        Copy-Item -LiteralPath (Join-Path $repositoryRoot $relativePath) -Destination (Join-Path $stageRoot $relativePath)
    }
    Copy-Item -LiteralPath $repositoryLicense -Destination (Join-Path $stageRoot 'licenses\dotnet\LICENSE.txt')
    Copy-Item -LiteralPath $repositoryNotices -Destination (Join-Path $stageRoot 'licenses\dotnet\ThirdPartyNotices.txt')
    Copy-Item -LiteralPath (Join-Path $repositoryRoot 'licenses\mcp\Apache-2.0.txt') -Destination (Join-Path $stageRoot 'licenses\mcp\Apache-2.0.txt')

    $evidence = [ordered]@{
        schemaVersion = '1.0'
        tool = [ordered]@{ name = 'RTTI Diff Explorer'; version = $Version }
        publish = [ordered]@{
            rid = 'win-x64'
            targetFramework = 'net8.0-windows'
            selfContained = $true
            singleFile = $true
            trimmed = $false
        }
        projectLicense = [ordered]@{
            path = 'LICENSE'
            sha256 = Get-Sha256 (Join-Path $stageRoot 'LICENSE')
        }
        dotnetNotices = @(
            [ordered]@{
                path = 'licenses/dotnet/LICENSE.txt'
                source = 'dotnet-installation/LICENSE.txt'
                sha256 = Get-Sha256 $installedLicense
            },
            [ordered]@{
                path = 'licenses/dotnet/ThirdPartyNotices.txt'
                source = 'dotnet-installation/ThirdPartyNotices.txt'
                sha256 = Get-Sha256 $installedNotices
            }
        )
        mcpSdk = [ordered]@{
            package = 'ModelContextProtocol'
            version = '2.3.0'
            license = 'Apache-2.0'
            licensePath = 'licenses/mcp/Apache-2.0.txt'
            sha256 = Get-Sha256 (Join-Path $stageRoot 'licenses\mcp\Apache-2.0.txt')
        }
    }
    Write-Utf8NoBom (Join-Path $stageRoot 'release-evidence.json') ($evidence | ConvertTo-Json -Depth 8)

    $candidateArchive = Join-Path $temporaryRoot $archiveName
    $candidateChecksum = Join-Path $temporaryRoot $checksumName
    New-DeterministicZip -StagePath $stageRoot -ArchivePath $candidateArchive
    $archiveHash = Get-Sha256 $candidateArchive
    Write-Utf8NoBom $candidateChecksum "$archiveHash  $archiveName`n"

    & (Join-Path $PSScriptRoot 'verify-release.ps1') `
        -ArchivePath $candidateArchive -ChecksumPath $candidateChecksum -ExpectedVersion $Version
    if ($LASTEXITCODE -ne 0) { throw 'Pre-promotion release verification failed.' }

    New-Item -ItemType Directory -Path $resolvedOutputDirectory -Force | Out-Null
    if ($Overwrite) {
        if (Test-Path -LiteralPath $finalArchive) { Remove-Item -LiteralPath $finalArchive -Force }
        if (Test-Path -LiteralPath $finalChecksum) { Remove-Item -LiteralPath $finalChecksum -Force }
    }
    Move-Item -LiteralPath $candidateArchive -Destination $finalArchive
    Move-Item -LiteralPath $candidateChecksum -Destination $finalChecksum

    & (Join-Path $PSScriptRoot 'verify-release.ps1') `
        -ArchivePath $finalArchive -ChecksumPath $finalChecksum -ExpectedVersion $Version
    if ($LASTEXITCODE -ne 0) { throw 'Post-promotion release verification failed.' }

    Write-Host "Release archive: $finalArchive"
    Write-Host "SHA-256: $archiveHash"
}
finally {
    if (Test-Path -LiteralPath $temporaryRoot) {
        Remove-Item -LiteralPath $temporaryRoot -Recurse -Force
    }
}
