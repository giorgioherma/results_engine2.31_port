param()

$ErrorActionPreference = 'Stop'
$repositoryRoot = Split-Path -Parent $PSScriptRoot
$publisher = Join-Path $PSScriptRoot 'publish-source.ps1'
if (-not (Test-Path -LiteralPath $publisher -PathType Leaf)) {
    throw "Source publisher is missing: $publisher"
}

$testRoot = Join-Path ([IO.Path]::GetTempPath()) ('rtti-diff-source-package-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $testRoot | Out-Null
try {
    & $publisher -Version '1.0.0' -OutputDirectory $testRoot

    $archive = Join-Path $testRoot 'RTTI-Diff-Explorer-1.0.0-source.zip'
    $checksum = "$archive.sha256"
    if (-not (Test-Path -LiteralPath $archive -PathType Leaf)) { throw 'Source archive was not created.' }
    if (-not (Test-Path -LiteralPath $checksum -PathType Leaf)) { throw 'Source checksum was not created.' }

    $expectedHash = (Get-Content -LiteralPath $checksum -Raw).Split(' ', [StringSplitOptions]::RemoveEmptyEntries)[0]
    $actualHash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($expectedHash -ne $actualHash) { throw 'Source checksum does not match the archive.' }

    Add-Type -AssemblyName System.IO.Compression
    $zip = [IO.Compression.ZipFile]::OpenRead($archive)
    try { $entries = @($zip.Entries | ForEach-Object FullName) }
    finally { $zip.Dispose() }

    foreach ($required in @(
        '.gitattributes',
        'README.md',
        'LICENSE',
        'THIRD-PARTY-NOTICES.md',
        'global.json',
        'RTTIDiffAnalyzer.sln',
        'docs/ARCHITECTURE.md',
        'src/RttiDiffExplorer.Desktop.Wpf/RttiDiffExplorer.Desktop.Wpf.csproj',
        'src/RttiDiffExplorer.Design.Wpf/RttiDiffExplorer.Design.Wpf.csproj',
        'tests/RttiDiffExplorer.Wpf.Tests/RttiDiffExplorer.Wpf.Tests.csproj',
        'eng/publish-source.ps1'
    )) {
        if ($entries -notcontains $required) { throw "Missing required source entry: $required" }
    }

    $forbidden = @($entries | Where-Object {
        $_ -match '(^|/)(\.git|\.superpowers|artifacts|dist|bin|obj|TestResults|coverage)(/|$)' -or
        $_ -match '^(Dumps|Reports)/' -or
        $_ -match '\.(user|suo|coverage)$'
    })
    if ($forbidden.Count -ne 0) { throw "Forbidden source entries: $($forbidden -join ', ')" }

    $extract = Join-Path $testRoot 'extract'
    [IO.Compression.ZipFile]::ExtractToDirectory($archive, $extract)
    $actualProfile = [Environment]::GetFolderPath('UserProfile')
    $textExtensions = @('.cs', '.csproj', '.json', '.md', '.mjs', '.props', '.ps1', '.sln', '.txt', '.xaml')
    $leaks = Get-ChildItem -LiteralPath $extract -Recurse -File | Where-Object {
        $textExtensions -contains $_.Extension -and
        (Get-Content -LiteralPath $_.FullName -Raw).IndexOf(
            $actualProfile,
            [StringComparison]::OrdinalIgnoreCase) -ge 0
    }
    if ($leaks) { throw "Actual user profile leaked into source archive: $($leaks.FullName -join ', ')" }

    Write-Host "PASS source package ($($entries.Count) files, sha256 $actualHash)"
}
finally {
    $resolved = [IO.Path]::GetFullPath($testRoot)
    $temporaryRoot = [IO.Path]::GetFullPath([IO.Path]::GetTempPath())
    if (-not $resolved.StartsWith($temporaryRoot, [StringComparison]::OrdinalIgnoreCase)) {
        throw 'Unsafe source-package test cleanup path.'
    }
    if (Test-Path -LiteralPath $resolved) { Remove-Item -LiteralPath $resolved -Recurse -Force }
}
