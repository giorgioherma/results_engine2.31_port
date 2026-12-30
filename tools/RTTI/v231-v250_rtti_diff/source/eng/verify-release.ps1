param(
    [string]$ArchivePath,
    [string]$ChecksumPath,
    [string]$ExpectedVersion
)

$ErrorActionPreference = 'Stop'

function Get-RttiDiffSha256 {
    param([Parameter(Mandatory = $true)][string]$Path)
    (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Remove-RttiDiffTemporaryTree {
    param([Parameter(Mandatory = $true)][string]$Path)
    $resolved = [System.IO.Path]::GetFullPath($Path)
    $temporary = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath()).TrimEnd('\') + '\'
    if (-not $resolved.StartsWith($temporary, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to remove a non-temporary verification path: $resolved"
    }
    for ($attempt = 0; $attempt -lt 10; $attempt++) {
        try {
            if (Test-Path -LiteralPath $resolved) { Remove-Item -LiteralPath $resolved -Recurse -Force }
            return
        }
        catch [System.UnauthorizedAccessException], [System.IO.IOException] {
            if ($attempt -eq 9) { throw }
            Start-Sleep -Milliseconds (50 * ($attempt + 1))
        }
    }
}

function Assert-NoRemoteHtmlAssets {
    param([Parameter(Mandatory = $true)][string]$HtmlPath)
    if (-not (Test-Path -LiteralPath $HtmlPath -PathType Leaf)) {
        throw "HTML report is missing: $HtmlPath"
    }
    $html = [System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $HtmlPath))
    if ($html -match '(?i)https?://|(?:src|href)\s*=\s*["'']\s*//|@import\s+[^;]*//') {
        throw 'The generated HTML report references a remote asset.'
    }
}

function Invoke-RttiDiffProcess {
    param(
        [Parameter(Mandatory = $true)][string]$Executable,
        [Parameter(Mandatory = $true)][string[]]$Arguments
    )
    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $Executable
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.Arguments = (($Arguments | ForEach-Object {
        $argument = [string]$_
        if ($argument -notmatch '[\s"]') { $argument }
        else { '"' + ($argument -replace '"', '\"') + '"' }
    }) -join ' ')
    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    try {
        if (-not $process.Start()) { throw "Unable to start $Executable." }
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        $process.WaitForExit()
        [pscustomobject]@{
            ExitCode = $process.ExitCode
            Stdout = $stdout.GetAwaiter().GetResult()
            Stderr = $stderr.GetAwaiter().GetResult()
        }
    }
    finally { $process.Dispose() }
}

function Get-RttiDiffPeSubsystem {
    param([Parameter(Mandatory = $true)][string]$Executable)
    [byte[]]$bytes = [System.IO.File]::ReadAllBytes($Executable)
    if ($bytes.Length -lt 256 -or $bytes[0] -ne 0x4D -or $bytes[1] -ne 0x5A) {
        throw "Invalid PE executable: $Executable"
    }
    $peOffset = [System.BitConverter]::ToInt32($bytes, 0x3C)
    if ($peOffset -lt 0 -or $peOffset + 96 -gt $bytes.Length -or
        $bytes[$peOffset] -ne 0x50 -or $bytes[$peOffset + 1] -ne 0x45) {
        throw "Invalid PE header: $Executable"
    }
    [System.BitConverter]::ToUInt16($bytes, $peOffset + 24 + 68)
}

function Assert-RttiDiffEvidence {
    param(
        [Parameter(Mandatory = $true)]$Evidence,
        [Parameter(Mandatory = $true)][string]$ExtractedRoot,
        [Parameter(Mandatory = $true)][string]$Version
    )
    if ($Evidence.schemaVersion -ne '1.0') { throw 'Unsupported release evidence schema.' }
    if ($Evidence.tool.name -ne 'RTTI Diff Explorer') { throw 'Unexpected tool name in release evidence.' }
    if ($Evidence.tool.version -ne $Version) { throw "Release evidence version must be $Version." }
    if ($Evidence.publish.rid -ne 'win-x64') { throw 'Release RID must be win-x64.' }
    if ($Evidence.publish.targetFramework -ne 'net8.0-windows') { throw 'Release target framework must be net8.0-windows.' }
    if ($Evidence.publish.selfContained -ne $true) { throw 'Release must be self-contained.' }
    if ($Evidence.publish.singleFile -ne $true) { throw 'Release must be a single file executable.' }
    if ($Evidence.publish.trimmed -ne $false) { throw 'Release must not be trimmed.' }

    if ($Evidence.projectLicense.path -ne 'LICENSE') { throw 'Project license evidence must target LICENSE.' }
    $licensePath = Join-Path $ExtractedRoot 'LICENSE'
    if (-not (Test-Path -LiteralPath $licensePath -PathType Leaf)) { throw 'The final project LICENSE is missing.' }
    if ((Get-Item -LiteralPath $licensePath).Length -eq 0) { throw 'The final project LICENSE is empty.' }
    if ((Get-RttiDiffSha256 $licensePath) -ne $Evidence.projectLicense.sha256) {
        throw 'Project license hash does not match release evidence.'
    }

    $expectedNoticePaths = @(
        'licenses/dotnet/LICENSE.txt',
        'licenses/dotnet/ThirdPartyNotices.txt'
    )
    $noticeByPath = @{}
    foreach ($notice in @($Evidence.dotnetNotices)) { $noticeByPath[$notice.path] = $notice }
    foreach ($relativePath in $expectedNoticePaths) {
        if (-not $noticeByPath.ContainsKey($relativePath)) {
            throw "Missing .NET notice evidence for $relativePath."
        }
        $notice = $noticeByPath[$relativePath]
        if ([string]::IsNullOrWhiteSpace($notice.source)) {
            throw "Missing installed source path for $relativePath."
        }
        if ([System.IO.Path]::IsPathRooted([string]$notice.source) -or
            [string]$notice.source -match '^[A-Za-z]:[\\/]' -or
            [string]$notice.source -match '^\\\\') {
            throw "Release evidence contains an absolute source path for $relativePath."
        }
        $localPath = Join-Path $ExtractedRoot ($relativePath -replace '/', '\')
        if ((Get-RttiDiffSha256 $localPath) -ne $notice.sha256) {
            throw ".NET notice hash mismatch for $relativePath."
        }
    }

    if ($Evidence.mcpSdk.package -ne 'ModelContextProtocol' -or $Evidence.mcpSdk.version -ne '2.3.0') {
        throw 'Unexpected MCP SDK release evidence.'
    }
    if ($Evidence.mcpSdk.license -ne 'Apache-2.0' -or $Evidence.mcpSdk.licensePath -ne 'licenses/mcp/Apache-2.0.txt') {
        throw 'MCP SDK Apache-2.0 license evidence is missing.'
    }
    $mcpLicensePath = Join-Path $ExtractedRoot 'licenses\mcp\Apache-2.0.txt'
    if (-not (Test-Path -LiteralPath $mcpLicensePath -PathType Leaf)) {
        throw 'The MCP SDK Apache-2.0 license is missing.'
    }
    if ((Get-RttiDiffSha256 $mcpLicensePath) -ne $Evidence.mcpSdk.sha256) {
        throw 'MCP SDK license hash does not match release evidence.'
    }
}

function Invoke-RttiDiffMcpSmoke {
    param(
        [Parameter(Mandatory = $true)][string]$Executable,
        [Parameter(Mandatory = $true)][string]$DataRoot
    )
    New-Item -ItemType Directory -Path $DataRoot -Force | Out-Null
    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $Executable
    $startInfo.Arguments = 'mcp --stdio'
    $startInfo.UseShellExecute = $false
    $startInfo.CreateNoWindow = $true
    $startInfo.RedirectStandardInput = $true
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $startInfo.EnvironmentVariables['RTTI_DIFF_EXPLORER_DATA_ROOT'] = $DataRoot
    $process = [System.Diagnostics.Process]::new()
    $process.StartInfo = $startInfo
    $started = $false
    try {
        if (-not $process.Start()) { throw 'Unable to start the extracted MCP server.' }
        $started = $true
        $initialize = '{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"release-verifier","version":"1.0"}}}'
        $process.StandardInput.WriteLine($initialize)
        $process.StandardInput.Flush()
        $initializeRead = $process.StandardOutput.ReadLineAsync()
        if (-not $initializeRead.Wait(10000)) { throw 'Extracted MCP initialize timed out.' }
        $initializeResponse = $initializeRead.GetAwaiter().GetResult() | ConvertFrom-Json
        if ($initializeResponse.id -ne 1 -or $initializeResponse.result.serverInfo.name -ne 'rtti-diff-explorer') {
            throw 'Extracted MCP initialize returned an unexpected response.'
        }

        $process.StandardInput.WriteLine('{"jsonrpc":"2.0","method":"notifications/initialized"}')
        $process.StandardInput.WriteLine('{"jsonrpc":"2.0","id":2,"method":"tools/list","params":{}}')
        $process.StandardInput.Flush()
        $toolsRead = $process.StandardOutput.ReadLineAsync()
        if (-not $toolsRead.Wait(10000)) { throw 'Extracted MCP tools/list timed out.' }
        $toolsResponse = $toolsRead.GetAwaiter().GetResult() | ConvertFrom-Json
        $actualTools = @($toolsResponse.result.tools | ForEach-Object { $_.name })
        $expectedTools = @(
            'get_server_status', 'list_allowed_folders', 'list_dumps', 'validate_dump', 'list_reports',
            'get_report_summary', 'search_changes', 'list_affected_owners', 'get_change_details', 'get_entity_context',
            'get_source_fragments', 'compare_dumps', 'get_job_status', 'cancel_job', 'export_context_pack'
        )
        if (($actualTools -join '|') -ne ($expectedTools -join '|')) {
            throw "Extracted MCP tool contract mismatch: $($actualTools -join ', ')."
        }

        $process.StandardInput.Close()
        if (-not $process.WaitForExit(10000)) {
            $process.Kill()
            throw 'Extracted MCP server did not stop cleanly at EOF.'
        }
        if ($process.ExitCode -ne 0) { throw "Extracted MCP server exited $($process.ExitCode)." }
        $stderr = $process.StandardError.ReadToEnd()
        if ($stderr -notmatch 'MCP stdio server starting') { throw 'Extracted MCP diagnostic stream is missing.' }
    }
    finally {
        if ($started -and -not $process.HasExited) { $process.Kill() }
        $process.Dispose()
    }
}

function Invoke-RttiDiffReleaseSmoke {
    param(
        [Parameter(Mandatory = $true)][string]$ExtractedRoot,
        [Parameter(Mandatory = $true)][string]$Version,
        [Parameter(Mandatory = $true)][string]$TemporaryRoot
    )
    $guiExecutable = Join-Path $ExtractedRoot 'RTTIDiffExplorer.exe'
    $cliExecutable = Join-Path $ExtractedRoot 'RTTIDiffExplorer.Cli.exe'
    if ((Get-RttiDiffPeSubsystem $guiExecutable) -ne 2) {
        throw 'RTTIDiffExplorer.exe must use the Windows GUI subsystem.'
    }
    if ((Get-RttiDiffPeSubsystem $cliExecutable) -ne 3) {
        throw 'RTTIDiffExplorer.Cli.exe must use the Windows console subsystem.'
    }
    $versionRun = Invoke-RttiDiffProcess -Executable $cliExecutable -Arguments @('--version')
    $reportedVersion = $versionRun.Stdout.Trim()
    if ($versionRun.ExitCode -ne 0 -or $reportedVersion -ne $Version) {
        throw "Executable version check failed; expected $Version, received '$reportedVersion'."
    }
    $helpRun = Invoke-RttiDiffProcess -Executable $cliExecutable -Arguments @('--help')
    if ($helpRun.ExitCode -ne 0 -or $helpRun.Stdout -notmatch 'RTTIDiffExplorer\.Cli\.exe compare') {
        throw 'Executable help check failed.'
    }

    $oldRoot = Join-Path $TemporaryRoot 'smoke-old\json'
    $newRoot = Join-Path $TemporaryRoot 'smoke-new\json'
    New-Item -ItemType Directory -Path $oldRoot -Force | Out-Null
    New-Item -ItemType Directory -Path $newRoot -Force | Out-Null
    foreach ($jsonRoot in @($oldRoot, $newRoot)) {
        foreach ($category in @('classes', 'enums', 'bitfields')) {
            New-Item -ItemType Directory -Path (Join-Path $jsonRoot $category) -Force | Out-Null
        }
        [System.IO.File]::WriteAllText(
            (Join-Path $jsonRoot 'classes\ReleaseSmokeClass.json'),
            '{"parent":null,"name":"ReleaseSmokeClass","flags":0,"props":[],"funcs":[]}',
            [System.Text.UTF8Encoding]::new($false))
        [System.IO.File]::WriteAllText(
            (Join-Path $jsonRoot 'enums\ReleaseSmokeEnum.json'),
            '{"name":"ReleaseSmokeEnum","members":[]}',
            [System.Text.UTF8Encoding]::new($false))
        [System.IO.File]::WriteAllText(
            (Join-Path $jsonRoot 'bitfields\ReleaseSmokeFlags.json'),
            '{"name":"ReleaseSmokeFlags","members":[]}',
            [System.Text.UTF8Encoding]::new($false))
    }
    [System.IO.File]::WriteAllText(
        (Join-Path $oldRoot 'globals.json'),
        '{"funcs":[{"fullName":"ReleaseSmoke","shortName":"ReleaseSmoke","flags":0}]}',
        [System.Text.UTF8Encoding]::new($false))
    [System.IO.File]::WriteAllText(
        (Join-Path $newRoot 'globals.json'),
        '{"funcs":[]}',
        [System.Text.UTF8Encoding]::new($false))

    $reportRoot = Join-Path $TemporaryRoot 'smoke-report'
    $comparisonRun = Invoke-RttiDiffProcess -Executable $cliExecutable -Arguments @(
        'compare', '--old', (Split-Path -Parent $oldRoot), '--new', (Split-Path -Parent $newRoot),
        '--output', $reportRoot, '--format', 'all')
    if ($comparisonRun.ExitCode -ne 0) {
        throw "Release smoke comparison failed: $($comparisonRun.Stderr)"
    }
    $files = @(Get-ChildItem -LiteralPath $reportRoot -File | ForEach-Object Name | Sort-Object)
    $expectedFiles = @('rtti-diff-manifest.json', 'rtti-diff-navigation.json', 'rtti-diff-report.html', 'rtti-diff-report.json', 'rtti-diff-report.md')
    if (($files -join '|') -ne ($expectedFiles -join '|')) {
        throw "Release smoke comparison emitted unexpected files: $($files -join ', ')."
    }
    Assert-NoRemoteHtmlAssets -HtmlPath (Join-Path $reportRoot 'rtti-diff-report.html')

    $manifest = Get-Content -LiteralPath (Join-Path $reportRoot 'rtti-diff-manifest.json') -Raw | ConvertFrom-Json
    foreach ($artifact in @($manifest.artifacts)) {
        $artifactPath = Join-Path $reportRoot $artifact.fileName
        if (-not (Test-Path -LiteralPath $artifactPath -PathType Leaf)) {
            throw "Smoke manifest artifact is missing: $($artifact.fileName)."
        }
        if ((Get-RttiDiffSha256 $artifactPath) -ne $artifact.sha256) {
            throw "Smoke manifest hash mismatch: $($artifact.fileName)."
        }
    }

    $canonical = Get-Content -LiteralPath (Join-Path $reportRoot 'rtti-diff-report.json') -Raw | ConvertFrom-Json
    $changeId = [string]$canonical.changes[0].id
    if ([string]::IsNullOrWhiteSpace($changeId)) { throw 'Smoke report did not contain a stable change ID.' }
    $contextPath = Join-Path $TemporaryRoot 'smoke-context.json'
    $contextRun = Invoke-RttiDiffProcess -Executable $cliExecutable -Arguments @(
        'context', '--report', $reportRoot, '--change', $changeId, '--output', $contextPath)
    if ($contextRun.ExitCode -ne 0) {
        throw "Release smoke context export failed: $($contextRun.Stderr)"
    }
    $context = Get-Content -LiteralPath $contextPath -Raw | ConvertFrom-Json
    if ($context.schemaVersion -ne '1.0' -or $context.changes.Count -ne 1 -or $context.changes[0].id -ne $changeId) {
        throw 'Release smoke context pack is inconsistent.'
    }

    $missingChangeRun = Invoke-RttiDiffProcess -Executable $cliExecutable -Arguments @(
        'context', '--report', $reportRoot, '--change', 'missing-change', '--output', (Join-Path $TemporaryRoot 'missing-context.json'))
    $existingOutputRun = Invoke-RttiDiffProcess -Executable $cliExecutable -Arguments @(
        'context', '--report', $reportRoot, '--change', $changeId, '--output', $contextPath)
    if ($missingChangeRun.ExitCode -ne 3) { throw "Context input error must exit 3, received $($missingChangeRun.ExitCode)." }
    if ($existingOutputRun.ExitCode -ne 4) { throw "Context output error must exit 4, received $($existingOutputRun.ExitCode)." }

    Invoke-RttiDiffMcpSmoke -Executable $cliExecutable -DataRoot (Join-Path $TemporaryRoot 'mcp-data')
}

function Test-RttiDiffRelease {
    param(
        [Parameter(Mandatory = $true)][string]$ArchivePath,
        [Parameter(Mandatory = $true)][string]$ChecksumPath,
        [Parameter(Mandatory = $true)][string]$ExpectedVersion
    )
    $resolvedArchive = (Resolve-Path -LiteralPath $ArchivePath).Path
    $resolvedChecksum = (Resolve-Path -LiteralPath $ChecksumPath).Path
    $expectedArchiveName = "RTTI-Diff-Explorer-$ExpectedVersion-win-x64.zip"
    if ([System.IO.Path]::GetFileName($resolvedArchive) -ne $expectedArchiveName) {
        throw "Archive name must be $expectedArchiveName."
    }

    $checksumLine = ([System.IO.File]::ReadAllText($resolvedChecksum)).Trim()
    if ($checksumLine -notmatch '^([0-9a-fA-F]{64})\s+\*?(.+)$') {
        throw 'Invalid SHA-256 checksum file format.'
    }
    if ($Matches[2] -ne $expectedArchiveName) { throw 'Checksum filename does not match the archive.' }
    if ((Get-RttiDiffSha256 $resolvedArchive) -ne $Matches[1].ToLowerInvariant()) {
        throw 'Archive checksum mismatch.'
    }

    Add-Type -AssemblyName System.IO.Compression
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($resolvedArchive)
    try {
        $entries = @($archive.Entries | Where-Object { -not [string]::IsNullOrEmpty($_.Name) } | ForEach-Object { $_.FullName })
        foreach ($entry in $entries) {
            if ($entry.Contains('\') -or $entry.StartsWith('/') -or $entry -match '(^|/)\.\.(/|$)') {
                throw "Unsafe archive entry: $entry"
            }
            if ($entry -ieq 'RTTIDiffAnalyzer.exe') {
                throw 'The former executable RTTIDiffAnalyzer.exe is forbidden in Explorer packages.'
            }
            if ($entry -match '(?i)(^|/)(?:bin|obj|TestResults)(/|$)|\.(?:pdb|trx|coverage)$') {
                throw "A build or test output was accidentally included: $entry"
            }
            if ($entry -match '(?i)(dump|rtti-diff-report\.(?:html|json|md)$|(^|/)\.codex/|config\.toml$|settings\.json$|(^|/)logs?/|appsettings.*\.json$)') {
                throw "Private data or runtime configuration was accidentally included: $entry"
            }
        }
        $requiredEntries = @(
            'LICENSE',
            'README.md',
            'RTTIDiffExplorer.exe',
            'RTTIDiffExplorer.Cli.exe',
            'THIRD-PARTY-NOTICES.md',
            'docs/CLI.md',
            'docs/MCP.md',
            'docs/ARCHITECTURE.md',
            'docs/RELEASE-CHECKLIST.md',
            'docs/qualification/wpf-ui-manual-checklist.md',
            'docs/qualification/wpf-release-evidence.md',
            'licenses/dotnet/LICENSE.txt',
            'licenses/dotnet/ThirdPartyNotices.txt',
            'licenses/mcp/Apache-2.0.txt',
            'schemas/rtti-diff-report.schema.json',
            'schemas/rtti-diff-manifest.schema.json',
            'schemas/rtti-diff-navigation.schema.json',
            'schemas/rtti-context-pack.schema.json',
            'release-evidence.json'
        )
        foreach ($required in $requiredEntries) {
            if ($entries -notcontains $required) {
                throw "Missing required archive entry '$required'; nested roots are not allowed."
            }
        }
        foreach ($entry in $entries) {
            if ($requiredEntries -notcontains $entry) { throw "Unexpected archive entry '$entry'." }
        }

        $temporaryRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('rtti-diff-release-verify-' + [guid]::NewGuid().ToString('N'))
        New-Item -ItemType Directory -Path $temporaryRoot | Out-Null
        try {
            $extractedRoot = Join-Path $temporaryRoot 'extracted'
            [System.IO.Compression.ZipFile]::ExtractToDirectory($resolvedArchive, $extractedRoot)
            $evidence = Get-Content -LiteralPath (Join-Path $extractedRoot 'release-evidence.json') -Raw | ConvertFrom-Json
            Assert-RttiDiffEvidence -Evidence $evidence -ExtractedRoot $extractedRoot -Version $ExpectedVersion
            Invoke-RttiDiffReleaseSmoke -ExtractedRoot $extractedRoot -Version $ExpectedVersion -TemporaryRoot $temporaryRoot
        }
        finally {
            Remove-RttiDiffTemporaryTree -Path $temporaryRoot
        }
    }
    finally {
        $archive.Dispose()
    }
    Write-Host "Verified $expectedArchiveName"
}

if ($MyInvocation.InvocationName -ne '.') {
    if ([string]::IsNullOrWhiteSpace($ArchivePath) -or
        [string]::IsNullOrWhiteSpace($ChecksumPath) -or
        [string]::IsNullOrWhiteSpace($ExpectedVersion)) {
        throw 'ArchivePath, ChecksumPath, and ExpectedVersion are required.'
    }
    Test-RttiDiffRelease -ArchivePath $ArchivePath -ChecksumPath $ChecksumPath -ExpectedVersion $ExpectedVersion
}
