param(
    [Parameter(Mandatory = $true)][string]$ExecutablePath,
    [Parameter(Mandatory = $true)][string]$OldDumpPath,
    [Parameter(Mandatory = $true)][string]$NewDumpPath,
    [string]$OldLabel = 'Cyberpunk 2077 2.31',
    [string]$NewLabel = 'Cyberpunk 2077 2.5',
    [string]$ArtifactsDirectory,
    [ValidateSet('Exact', 'DocumentOnly', 'Ambiguous', 'MissingSide', 'SourceChanged', 'SourceUnavailable')]
    [string[]]$SourceEvidenceStates = @(),
    [switch]$Overwrite
)

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($ArtifactsDirectory)) {
    $ArtifactsDirectory = Join-Path $repositoryRoot 'artifacts\qualification\2.31-to-2.5'
}

function Quote-NativeArgument {
    param([string]$Value)
    '"' + ($Value -replace '"', '\"') + '"'
}

function Get-Sha256 {
    param([string]$Path)
    (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

function Write-Utf8NoBom {
    param([string]$Path, [string]$Content)
    [System.IO.File]::WriteAllText($Path, $Content, [System.Text.UTF8Encoding]::new($false))
}

function Get-SourceMetadataSnapshot {
    param([string]$Path)
    if (Test-Path -LiteralPath $Path -PathType Leaf) {
        $file = Get-Item -LiteralPath $Path
        return [ordered]@{
            kind = 'File'
            fileCount = 1
            totalBytes = $file.Length
            latestWriteUtcTicks = $file.LastWriteTimeUtc.Ticks
            metadataHash = Get-Sha256 $Path
        }
    }

    if (-not (Test-Path -LiteralPath $Path -PathType Container)) {
        throw 'Dump source must be an existing file or directory.'
    }
    $root = [System.IO.Path]::GetFullPath($Path).TrimEnd('\')
    $files = @(Get-ChildItem -LiteralPath $root -Recurse -Force -File | Sort-Object FullName)
    $hash = [System.Security.Cryptography.IncrementalHash]::CreateHash(
        [System.Security.Cryptography.HashAlgorithmName]::SHA256)
    $totalBytes = 0L
    $latestTicks = 0L
    try {
        foreach ($file in $files) {
            $relative = $file.FullName.Substring($root.Length).TrimStart('\') -replace '\\', '/'
            $line = "$relative`0$($file.Length)`0$($file.LastWriteTimeUtc.Ticks)`n"
            $hash.AppendData([System.Text.Encoding]::UTF8.GetBytes($line))
            $totalBytes += $file.Length
            if ($file.LastWriteTimeUtc.Ticks -gt $latestTicks) { $latestTicks = $file.LastWriteTimeUtc.Ticks }
        }
        $metadataHash = [Convert]::ToHexString($hash.GetHashAndReset()).ToLowerInvariant()
    }
    finally { $hash.Dispose() }
    return [ordered]@{
        kind = 'Directory'
        fileCount = $files.Count
        totalBytes = $totalBytes
        latestWriteUtcTicks = $latestTicks
        metadataHash = $metadataHash
    }
}

function Test-SourceMetadataUnchanged {
    param($Before, $After)
    $Before.kind -eq $After.kind -and
    $Before.fileCount -eq $After.fileCount -and
    $Before.totalBytes -eq $After.totalBytes -and
    $Before.latestWriteUtcTicks -eq $After.latestWriteUtcTicks -and
    $Before.metadataHash -eq $After.metadataHash
}

$resolvedExecutable = (Resolve-Path -LiteralPath $ExecutablePath).Path
$resolvedOld = (Resolve-Path -LiteralPath $OldDumpPath).Path
$resolvedNew = (Resolve-Path -LiteralPath $NewDumpPath).Path
$resolvedArtifacts = [System.IO.Path]::GetFullPath($ArtifactsDirectory)
if (-not (Test-Path -LiteralPath $resolvedExecutable -PathType Leaf)) { throw 'ExecutablePath must be a file.' }
if ($resolvedOld -eq $resolvedNew) { throw 'Old and new dump paths must be different.' }
$oldSourceBefore = Get-SourceMetadataSnapshot $resolvedOld
$newSourceBefore = Get-SourceMetadataSnapshot $resolvedNew

$arguments = @(
    'compare',
    '--old', $resolvedOld,
    '--new', $resolvedNew,
    '--old-label', $OldLabel,
    '--new-label', $NewLabel,
    '--output', $resolvedArtifacts,
    '--format', 'all'
)
if ($Overwrite) { $arguments += '--overwrite' }

$processInfo = [System.Diagnostics.ProcessStartInfo]::new()
$processInfo.FileName = $resolvedExecutable
$processInfo.Arguments = (($arguments | ForEach-Object { Quote-NativeArgument $_ }) -join ' ')
$processInfo.UseShellExecute = $false
$processInfo.CreateNoWindow = $true
$processInfo.RedirectStandardOutput = $true
$processInfo.RedirectStandardError = $true
$process = [System.Diagnostics.Process]::new()
$process.StartInfo = $processInfo

$stopwatch = [System.Diagnostics.Stopwatch]::StartNew()
if (-not $process.Start()) { throw 'Unable to start RTTI Diff Explorer.' }
$stdoutTask = $process.StandardOutput.ReadToEndAsync()
$stderrTask = $process.StandardError.ReadToEndAsync()
$peakWorkingSet = 0L
while (-not $process.WaitForExit(100)) {
    try {
        $process.Refresh()
        if ($process.WorkingSet64 -gt $peakWorkingSet) { $peakWorkingSet = $process.WorkingSet64 }
    }
    catch { }
}
$process.Refresh()
if ($process.PeakWorkingSet64 -gt $peakWorkingSet) { $peakWorkingSet = $process.PeakWorkingSet64 }
$stopwatch.Stop()
$stdout = $stdoutTask.GetAwaiter().GetResult().Trim()
$stderr = $stderrTask.GetAwaiter().GetResult().Trim()
$exitCode = $process.ExitCode

if (-not (Test-Path -LiteralPath $resolvedArtifacts -PathType Container)) {
    throw "Comparison produced no report directory. Exit $exitCode. $stderr"
}
$oldSourceAfter = Get-SourceMetadataSnapshot $resolvedOld
$newSourceAfter = Get-SourceMetadataSnapshot $resolvedNew
$sourceMetadataUnchanged =
    (Test-SourceMetadataUnchanged $oldSourceBefore $oldSourceAfter) -and
    (Test-SourceMetadataUnchanged $newSourceBefore $newSourceAfter)
$expectedProductFiles = @(
    'rtti-diff-manifest.json',
    'rtti-diff-navigation.json',
    'rtti-diff-report.json',
    'rtti-diff-report.md',
    'rtti-diff-report.html'
)
$sourceCopiesInOutput = @(
    Get-ChildItem -LiteralPath $resolvedArtifacts -Recurse -Force -File |
        Where-Object { $expectedProductFiles -notcontains $_.Name }
).Count -gt 0
Write-Utf8NoBom (Join-Path $resolvedArtifacts 'qualification-stdout.json') ($stdout + "`n")
Write-Utf8NoBom (Join-Path $resolvedArtifacts 'qualification-stderr.txt') ($stderr + "`n")
if ($exitCode -ne 0) { throw "Comparison failed with exit $exitCode. $stderr" }

$manifestPath = Join-Path $resolvedArtifacts 'rtti-diff-manifest.json'
$jsonPath = Join-Path $resolvedArtifacts 'rtti-diff-report.json'
$markdownPath = Join-Path $resolvedArtifacts 'rtti-diff-report.md'
$htmlPath = Join-Path $resolvedArtifacts 'rtti-diff-report.html'
$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$report = Get-Content -LiteralPath $jsonPath -Raw | ConvertFrom-Json
$summary = $stdout | ConvertFrom-Json

$artifactHashesValid = $true
foreach ($artifact in @($manifest.artifacts)) {
    $artifactPath = Join-Path $resolvedArtifacts $artifact.fileName
    if (-not (Test-Path -LiteralPath $artifactPath -PathType Leaf) -or
        (Get-Sha256 $artifactPath) -ne $artifact.sha256 -or
        (Get-Item -LiteralPath $artifactPath).Length -ne $artifact.byteLength) {
        $artifactHashesValid = $false
    }
}
$summaryConsistent =
    $summary.total -eq $report.summary.total -and
    $summary.breaking -eq $report.summary.bySeverity.Breaking -and
    $summary.reviewRequired -eq $report.summary.bySeverity.ReviewRequired -and
    $summary.compatible -eq $report.summary.bySeverity.Compatible -and
    $summary.informational -eq $report.summary.bySeverity.Informational -and
    $report.summary.total -eq @($report.changes).Count
$markdown = [System.IO.File]::ReadAllText($markdownPath)
$markdownConsistent = $markdown.Contains("Total changes: **$($report.summary.total)**")
$html = [System.IO.File]::ReadAllText($htmlPath)
$htmlOffline = $html -notmatch '(?i)https?://|(?:src|href)\s*=\s*["'']\s*//|@import\s+[^;]*//'
$reportConsistency = $artifactHashesValid -and $summaryConsistent -and $markdownConsistent -and $htmlOffline -and
    $sourceMetadataUnchanged -and -not $sourceCopiesInOutput

$sizes = [ordered]@{}
foreach ($file in Get-ChildItem -LiteralPath $resolvedArtifacts -File | Sort-Object Name) {
    $sizes[$file.Name] = $file.Length
}
$evidence = [ordered]@{
    schemaVersion = '1.0'
    qualifiedAtUtc = [DateTimeOffset]::UtcNow.ToString('O')
    executable = [ordered]@{
        path = $resolvedExecutable
        sha256 = Get-Sha256 $resolvedExecutable
        version = (& $resolvedExecutable --version | Out-String).Trim()
    }
    inputs = [ordered]@{
        old = [ordered]@{
            path = $resolvedOld
            declaredLabel = $OldLabel
            containerHash = $report.sources.old.containerHash
            contentHash = $report.sources.old.contentHash
            sourceKind = $report.sources.old.sourceKind
            metadataBefore = $oldSourceBefore
            metadataAfter = $oldSourceAfter
        }
        new = [ordered]@{
            path = $resolvedNew
            declaredLabel = $NewLabel
            containerHash = $report.sources.new.containerHash
            contentHash = $report.sources.new.contentHash
            sourceKind = $report.sources.new.sourceKind
            metadataBefore = $newSourceBefore
            metadataAfter = $newSourceAfter
        }
    }
    metrics = [ordered]@{
        elapsedMilliseconds = $stopwatch.ElapsedMilliseconds
        peakWorkingSetBytes = $peakWorkingSet
        exitCode = $exitCode
        changeCount = $report.summary.total
        outputSizes = $sizes
    }
    consistency = [ordered]@{
        manifestArtifactHashes = $artifactHashesValid
        machineSummaryMatchesJson = $summaryConsistent
        markdownSummaryMatchesJson = $markdownConsistent
        htmlHasNoRemoteAssets = $htmlOffline
        sourceMetadataUnchanged = $sourceMetadataUnchanged
        sourceCopiesInOutput = $sourceCopiesInOutput
        passed = $reportConsistency
    }
    sourceEvidence = [ordered]@{
        status = if ($SourceEvidenceStates.Count -gt 0) { 'OWNER-OBSERVED' } else { 'NOT TESTED' }
        states = @($SourceEvidenceStates | Sort-Object -Unique)
        note = 'Supply only states observed during the read-only native/MCP source smoke; no state is inferred by this harness.'
    }
    gameRuntimeTesting = 'NOT TESTED - the tool does not launch or modify Cyberpunk 2077.'
}
$evidencePath = Join-Path $resolvedArtifacts 'qualification-evidence.json'
Write-Utf8NoBom $evidencePath (($evidence | ConvertTo-Json -Depth 10) + "`n")
if (-not $reportConsistency) { throw "Qualification report consistency failed. See $evidencePath" }

Write-Host "Qualification passed: $evidencePath"
Write-Host "Changes: $($report.summary.total); elapsed: $($stopwatch.ElapsedMilliseconds) ms; peak working set: $peakWorkingSet bytes"
