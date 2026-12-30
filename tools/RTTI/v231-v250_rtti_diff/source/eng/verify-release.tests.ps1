param()

$ErrorActionPreference = 'Stop'

$verifierPath = Join-Path $PSScriptRoot 'verify-release.ps1'
if (-not (Test-Path -LiteralPath $verifierPath -PathType Leaf)) {
    throw "Release verifier is missing: $verifierPath"
}

. $verifierPath

$repositoryRoot = Split-Path -Parent $PSScriptRoot
$cliProject = Join-Path $repositoryRoot 'src\RttiDiffAnalyzer.Cli\RttiDiffAnalyzer.Cli.csproj'
$guiProject = Join-Path $repositoryRoot 'src\RttiDiffExplorer.Desktop.Wpf\RttiDiffExplorer.Desktop.Wpf.csproj'

$script:passed = 0
$script:failed = 0

function Assert-Throws {
    param([string]$Name, [scriptblock]$Action, [string]$MessagePattern)
    try {
        & $Action
        Write-Host "FAIL $Name (no exception)" -ForegroundColor Red
        $script:failed++
    }
    catch {
        if ($_.Exception.Message -notmatch $MessagePattern) {
            Write-Host "FAIL $Name ($($_.Exception.Message))" -ForegroundColor Red
            $script:failed++
            return
        }
        Write-Host "PASS $Name" -ForegroundColor Green
        $script:passed++
    }
}

function Assert-Passes {
    param([string]$Name, [scriptblock]$Action)
    try {
        & $Action
        Write-Host "PASS $Name" -ForegroundColor Green
        $script:passed++
    }
    catch {
        Write-Host "FAIL $Name ($($_.Exception.Message))" -ForegroundColor Red
        Write-Host $_.ScriptStackTrace -ForegroundColor DarkRed
        $script:failed++
    }
}

function Write-Utf8NoBom {
    param([string]$Path, [string]$Content)
    [System.IO.File]::WriteAllText($Path, $Content, [System.Text.UTF8Encoding]::new($false))
}

function Get-FileSha256 {
    param([string]$Path)
    (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function New-ValidStage {
    param([string]$StagePath)
    New-Item -ItemType Directory -Path (Join-Path $StagePath 'docs') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $StagePath 'docs\qualification') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $StagePath 'licenses\dotnet') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $StagePath 'licenses\mcp') -Force | Out-Null
    New-Item -ItemType Directory -Path (Join-Path $StagePath 'schemas') -Force | Out-Null
    Copy-Item -LiteralPath $testGuiExecutable -Destination (Join-Path $StagePath 'RTTIDiffExplorer.exe')
    Copy-Item -LiteralPath $testCliExecutable -Destination (Join-Path $StagePath 'RTTIDiffExplorer.Cli.exe')
    Write-Utf8NoBom (Join-Path $StagePath 'README.md') '# RTTI Diff Explorer'
    Write-Utf8NoBom (Join-Path $StagePath 'THIRD-PARTY-NOTICES.md') '# Notices'
    Write-Utf8NoBom (Join-Path $StagePath 'LICENSE') 'Synthetic project license for verifier tests.'
    Write-Utf8NoBom (Join-Path $StagePath 'docs\CLI.md') '# CLI'
    Write-Utf8NoBom (Join-Path $StagePath 'docs\MCP.md') '# MCP'
    Write-Utf8NoBom (Join-Path $StagePath 'docs\ARCHITECTURE.md') '# Architecture'
    Write-Utf8NoBom (Join-Path $StagePath 'docs\RELEASE-CHECKLIST.md') '# Release checklist'
    Write-Utf8NoBom (Join-Path $StagePath 'docs\qualification\wpf-ui-manual-checklist.md') '# WPF manual checklist'
    Write-Utf8NoBom (Join-Path $StagePath 'docs\qualification\wpf-release-evidence.md') '# WPF release evidence'
    foreach ($schema in @(
        'rtti-diff-report.schema.json',
        'rtti-diff-manifest.schema.json',
        'rtti-diff-navigation.schema.json',
        'rtti-context-pack.schema.json'
    )) {
        Write-Utf8NoBom (Join-Path $StagePath "schemas\$schema") "{`"title`":`"$schema`"}"
    }
    Write-Utf8NoBom (Join-Path $StagePath 'licenses\dotnet\LICENSE.txt') 'Synthetic .NET license.'
    Write-Utf8NoBom (Join-Path $StagePath 'licenses\dotnet\ThirdPartyNotices.txt') 'Synthetic .NET notices.'
    Write-Utf8NoBom (Join-Path $StagePath 'licenses\mcp\Apache-2.0.txt') 'Synthetic Apache-2.0 license.'

    $evidence = [ordered]@{
        schemaVersion = '1.0'
        tool = [ordered]@{ name = 'RTTI Diff Explorer'; version = '1.0.0' }
        publish = [ordered]@{
            rid = 'win-x64'
            targetFramework = 'net8.0-windows'
            selfContained = $true
            singleFile = $true
            trimmed = $false
        }
        projectLicense = [ordered]@{
            path = 'LICENSE'
            sha256 = Get-FileSha256 (Join-Path $StagePath 'LICENSE')
        }
        dotnetNotices = @(
            [ordered]@{
                path = 'licenses/dotnet/LICENSE.txt'
                source = 'dotnet-installation/LICENSE.txt'
                sha256 = Get-FileSha256 (Join-Path $StagePath 'licenses\dotnet\LICENSE.txt')
            },
            [ordered]@{
                path = 'licenses/dotnet/ThirdPartyNotices.txt'
                source = 'dotnet-installation/ThirdPartyNotices.txt'
                sha256 = Get-FileSha256 (Join-Path $StagePath 'licenses\dotnet\ThirdPartyNotices.txt')
            }
        )
        mcpSdk = [ordered]@{
            package = 'ModelContextProtocol'
            version = '2.3.0'
            license = 'Apache-2.0'
            licensePath = 'licenses/mcp/Apache-2.0.txt'
            sha256 = Get-FileSha256 (Join-Path $StagePath 'licenses\mcp\Apache-2.0.txt')
        }
    }
    Write-Utf8NoBom (Join-Path $StagePath 'release-evidence.json') ($evidence | ConvertTo-Json -Depth 8)
}

function New-ArchiveAndChecksum {
    param([string]$StagePath, [string]$ArchivePath, [string]$ChecksumPath)
    if (Test-Path -LiteralPath $ArchivePath) { Remove-RttiDiffTemporaryTree -Path $ArchivePath }
    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archiveStream = [System.IO.File]::Open($ArchivePath, [System.IO.FileMode]::CreateNew)
    try {
        $zip = [System.IO.Compression.ZipArchive]::new(
            $archiveStream,
            [System.IO.Compression.ZipArchiveMode]::Create,
            $true)
        try {
            foreach ($file in Get-ChildItem -LiteralPath $StagePath -Recurse -File | Sort-Object FullName) {
                $entryName = $file.FullName.Substring($StagePath.Length).TrimStart('\') -replace '\\', '/'
                $entry = $zip.CreateEntry($entryName, [System.IO.Compression.CompressionLevel]::Optimal)
                $inputStream = $file.OpenRead()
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
    $hash = Get-FileSha256 $ArchivePath
    Write-Utf8NoBom $ChecksumPath "$hash  $([System.IO.Path]::GetFileName($ArchivePath))`n"
}

function Invoke-Verifier {
    param([string]$ArchivePath, [string]$ChecksumPath)
    Test-RttiDiffRelease -ArchivePath $ArchivePath -ChecksumPath $ChecksumPath -ExpectedVersion '1.0.0'
}

$testRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('rtti-diff-release-tests-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testRoot | Out-Null
try {
    $testGuiPublish = Join-Path $testRoot 'publish-gui'
    $testCliPublish = Join-Path $testRoot 'publish-cli'
    & dotnet publish $guiProject -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=false --output $testGuiPublish --nologo | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Unable to publish the self-contained verifier-test GUI executable.' }
    & dotnet publish $cliProject -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:PublishTrimmed=false --output $testCliPublish --nologo | Out-Host
    if ($LASTEXITCODE -ne 0) { throw 'Unable to publish the self-contained verifier-test CLI executable.' }
    $testGuiExecutable = Join-Path $testGuiPublish 'RTTIDiffExplorer.exe'
    $testCliExecutable = Join-Path $testCliPublish 'RTTIDiffExplorer.Cli.exe'
    if (-not (Test-Path -LiteralPath $testGuiExecutable -PathType Leaf) -or
        -not (Test-Path -LiteralPath $testCliExecutable -PathType Leaf)) {
        throw 'Published verifier-test executables are missing.'
    }

    $stage = Join-Path $testRoot 'stage'
    $archive = Join-Path $testRoot 'RTTI-Diff-Explorer-1.0.0-win-x64.zip'
    $checksum = "$archive.sha256"

    New-ValidStage $stage
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Passes 'valid release' { Invoke-Verifier $archive $checksum }

    ($evidence = Get-Content -LiteralPath (Join-Path $stage 'release-evidence.json') -Raw | ConvertFrom-Json).publish.rid = 'win-arm64'
    Write-Utf8NoBom (Join-Path $stage 'release-evidence.json') ($evidence | ConvertTo-Json -Depth 8)
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'wrong RID' { Invoke-Verifier $archive $checksum } 'win-x64'

    if (Test-Path -LiteralPath $stage) { Remove-RttiDiffTemporaryTree -Path $stage }
    New-ValidStage $stage
    ($evidence = Get-Content -LiteralPath (Join-Path $stage 'release-evidence.json') -Raw | ConvertFrom-Json).publish.targetFramework = 'net9.0'
    Write-Utf8NoBom (Join-Path $stage 'release-evidence.json') ($evidence | ConvertTo-Json -Depth 8)
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'wrong framework' { Invoke-Verifier $archive $checksum } 'net8.0-windows'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    Remove-Item -LiteralPath (Join-Path $stage 'RTTIDiffExplorer.exe')
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'missing executable' { Invoke-Verifier $archive $checksum } 'Missing required archive entry'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    Remove-Item -LiteralPath (Join-Path $stage 'RTTIDiffExplorer.Cli.exe')
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'missing CLI executable' { Invoke-Verifier $archive $checksum } 'Missing required archive entry'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    Copy-Item -LiteralPath $testCliExecutable -Destination (Join-Path $stage 'RTTIDiffExplorer.exe') -Force
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'GUI has console subsystem' { Invoke-Verifier $archive $checksum } 'Windows GUI subsystem'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    Copy-Item -LiteralPath $testGuiExecutable -Destination (Join-Path $stage 'RTTIDiffExplorer.Cli.exe') -Force
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'CLI has GUI subsystem' { Invoke-Verifier $archive $checksum } 'Windows console subsystem'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    Remove-Item -LiteralPath (Join-Path $stage 'docs\CLI.md')
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'missing documentation' { Invoke-Verifier $archive $checksum } 'Missing required archive entry'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    Remove-Item -LiteralPath (Join-Path $stage 'docs\MCP.md')
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'missing MCP documentation' { Invoke-Verifier $archive $checksum } 'Missing required archive entry|MCP'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    Remove-Item -LiteralPath (Join-Path $stage 'licenses\mcp\Apache-2.0.txt')
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'missing MCP SDK license' { Invoke-Verifier $archive $checksum } 'Missing required archive entry|MCP SDK|Apache'

    foreach ($schema in @(
        'rtti-diff-report.schema.json',
        'rtti-diff-manifest.schema.json',
        'rtti-diff-navigation.schema.json',
        'rtti-context-pack.schema.json'
    )) {
        Remove-RttiDiffTemporaryTree -Path $stage
        New-ValidStage $stage
        Remove-Item -LiteralPath (Join-Path $stage "schemas\$schema")
        New-ArchiveAndChecksum $stage $archive $checksum
        Assert-Throws "missing schema $schema" { Invoke-Verifier $archive $checksum } 'Missing required archive entry|schema'
    }

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    Copy-Item -LiteralPath $testCliExecutable -Destination (Join-Path $stage 'RTTIDiffAnalyzer.exe')
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'former executable forbidden' { Invoke-Verifier $archive $checksum } 'former executable|RTTIDiffAnalyzer'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    Write-Utf8NoBom (Join-Path $stage 'debug.pdb') 'not allowed'
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'build symbol accidentally included' { Invoke-Verifier $archive $checksum } 'build or test output|debug\.pdb'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    New-Item -ItemType Directory -Path (Join-Path $stage 'TestResults') | Out-Null
    Write-Utf8NoBom (Join-Path $stage 'TestResults\results.trx') 'not allowed'
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'test output accidentally included' { Invoke-Verifier $archive $checksum } 'test output|TestResults'

    Remove-RttiDiffTemporaryTree -Path $stage
    $nestedStage = Join-Path $testRoot 'nested-stage\RTTI-Diff-Explorer'
    New-ValidStage $nestedStage
    New-ArchiveAndChecksum (Split-Path -Parent $nestedStage) $archive $checksum
    Assert-Throws 'nested archive root' { Invoke-Verifier $archive $checksum } 'nested root|Missing required archive entry'

    Remove-RttiDiffTemporaryTree -Path (Join-Path $testRoot 'nested-stage')
    if (Test-Path -LiteralPath $stage) { Remove-RttiDiffTemporaryTree -Path $stage }
    New-ValidStage $stage
    New-ArchiveAndChecksum $stage $archive $checksum
    Write-Utf8NoBom $checksum "$('0' * 64)  $([System.IO.Path]::GetFileName($archive))`n"
    Assert-Throws 'checksum mismatch' { Invoke-Verifier $archive $checksum } 'checksum'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    Remove-Item -LiteralPath (Join-Path $stage 'LICENSE')
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'missing project license' { Invoke-Verifier $archive $checksum } 'LICENSE|license'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    Write-Utf8NoBom (Join-Path $stage 'captured-dump.json') '{}'
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'dump accidentally included' { Invoke-Verifier $archive $checksum } 'dump|Unexpected archive entry'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    New-Item -ItemType Directory -Path (Join-Path $stage '.codex') | Out-Null
    Write-Utf8NoBom (Join-Path $stage '.codex\config.toml') '[mcp_servers.private]'
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'user Codex configuration accidentally included' { Invoke-Verifier $archive $checksum } 'configuration|config\.toml|Unexpected archive entry'

    Remove-RttiDiffTemporaryTree -Path $stage
    New-ValidStage $stage
    ($evidence = Get-Content -LiteralPath (Join-Path $stage 'release-evidence.json') -Raw | ConvertFrom-Json).dotnetNotices[0].source = 'C:\private\dotnet\LICENSE.txt'
    Write-Utf8NoBom (Join-Path $stage 'release-evidence.json') ($evidence | ConvertTo-Json -Depth 8)
    New-ArchiveAndChecksum $stage $archive $checksum
    Assert-Throws 'absolute evidence path' { Invoke-Verifier $archive $checksum } 'absolute|source path'

    $maliciousHtml = Join-Path $testRoot 'remote.html'
    Write-Utf8NoBom $maliciousHtml '<script src="https://cdn.example.invalid/report.js"></script>'
    Assert-Throws 'remote HTML asset' { Assert-NoRemoteHtmlAssets -HtmlPath $maliciousHtml } 'remote'
}
finally {
    if (Test-Path -LiteralPath $testRoot) {
        try { Remove-RttiDiffTemporaryTree -Path $testRoot }
        catch { Write-Warning "Temporary verifier test cleanup failed: $($_.Exception.Message)" }
    }
}

Write-Host "$script:passed passed; $script:failed failed"
if ($script:failed -ne 0) { exit 1 }
