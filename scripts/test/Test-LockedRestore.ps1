#Requires -Version 7.2
[CmdletBinding()]
param([string]$ResultsDirectory = 'artifacts/WF-00/locked-restore')
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
. (Join-Path $PSScriptRoot '../common/BuildInputs.ps1')
$resultsRoot = [IO.Path]::GetFullPath($ResultsDirectory, $repoRoot)
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('mywhms-lock-check-' + [Guid]::NewGuid().ToString('N'))
$paths = @('global.json', 'NuGet.config', 'Directory.Build.props', 'Directory.Packages.props', 'MyWHMS.WinForms.sln',
    'src/MyWHMS.WinForms/MyWHMS.WinForms.csproj', 'src/MyWHMS.WinForms/packages.lock.json',
    'tests/MyWHMS.Client.Tests/MyWHMS.Client.Tests.csproj', 'tests/MyWHMS.Client.Tests/packages.lock.json')
$phase = 'results-preflight'
$receiptReady = $false
function Save-LockedRestoreReceipt {
    $receipt.utc = [DateTime]::UtcNow.ToString('o')
    $receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $receiptPath -Encoding utf8NoBOM
    Copy-Item -LiteralPath $receiptPath -Destination $latestReceiptPath
}
try {
    $invocationId = [Guid]::NewGuid().ToString('N')
    $results = Join-Path $resultsRoot "runs/$invocationId"
    New-Item -ItemType Directory -Path $results | Out-Null
    $receiptPath = Join-Path $results 'locked-restore-receipt.json'
    $latestReceiptPath = Join-Path $resultsRoot 'locked-restore-receipt.json'
    if (Test-Path -LiteralPath $latestReceiptPath -PathType Leaf) {
        Copy-Item -LiteralPath $latestReceiptPath -Destination (Join-Path $results 'previous-locked-restore-receipt.json')
    }
    $receipt = [ordered]@{
        schemaVersion = 2; invocationId = $invocationId; startedUtc = [DateTime]::UtcNow.ToString('o'); utc = $null
        sourceSha = $null; worktreeDirty = $null; inputsSha256 = $null; locks = @()
        sdk = $null; githubRunId = $env:GITHUB_RUN_ID; githubRunAttempt = $env:GITHUB_RUN_ATTEMPT
        mutation = 'Serilog [4.4.2] -> [4.3.1] in isolated fixture'; resultsDirectory = $results
        command = @(); restoreExitCode = $null; diagnostic = $null; lockfilesUnchanged = $null
        failureStage = $phase; result = 'FAIL'
    }
    $receiptReady = $true
    Save-LockedRestoreReceipt
    $phase = 'source-preflight'
    $snapshot = Get-ClientBuildSnapshot -RepositoryRoot $repoRoot
    $receipt.sourceSha = $snapshot.sourceSha
    $receipt.worktreeDirty = $snapshot.worktreeDirty
    $receipt.inputsSha256 = $snapshot.inputs.sha256
    $receipt.locks = @($snapshot.inputs.files | Where-Object { $_.path -in @('src/MyWHMS.WinForms/packages.lock.json','tests/MyWHMS.Client.Tests/packages.lock.json') })
    if ($receipt.locks.Count -ne 2) { throw 'Both source lockfiles are required.' }
    $phase = 'fixture-setup'
    foreach ($path in $paths) {
        $destination = Join-Path $fixture $path
        New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $repoRoot $path) -Destination $destination
    }
    $phase = 'mutation'
    $central = Join-Path $fixture 'Directory.Packages.props'
    $before = Get-Content -LiteralPath $central -Raw
    $after = $before.Replace('Include="Serilog" Version="[4.4.2]"', 'Include="Serilog" Version="[4.3.1]"')
    if ($after -eq $before) { throw 'Locked-restore control needs an updated deliberate package delta.' }
    [IO.File]::WriteAllText($central, $after, [Text.UTF8Encoding]::new($true))
    $phase = 'restore'
    Push-Location $fixture
    try {
        $receipt.sdk = (& dotnet --version).Trim()
        if ($LASTEXITCODE -ne 0 -or $receipt.sdk -ne (Get-Content -LiteralPath 'global.json' -Raw | ConvertFrom-Json).sdk.version) {
            throw 'Cannot identify the exact restore SDK.'
        }
        $restoreArguments = @('restore','MyWHMS.WinForms.sln','--configfile','NuGet.config','--locked-mode','--verbosity','minimal','-p:Platform=x64','-m:1')
        $receipt.command = @('dotnet') + $restoreArguments
        & dotnet @restoreArguments 2>&1 | Tee-Object -FilePath (Join-Path $results 'negative-console.txt')
        $receipt.restoreExitCode = $LASTEXITCODE
    } finally { Pop-Location }
    $phase = 'negative-result'
    $output = Get-Content -LiteralPath (Join-Path $results 'negative-console.txt') -Raw
    if ($receipt.restoreExitCode -eq 0 -or $output -notmatch 'NU1004') { throw 'Changed package input was not rejected by the expected locked-restore error NU1004.' }
    $receipt.diagnostic = 'NU1004'
    foreach ($lock in $receipt.locks) {
        if ((Get-FileHash -LiteralPath (Join-Path $fixture $lock.path) -Algorithm SHA256).Hash.ToLowerInvariant() -ne $lock.sha256) {
            throw 'Locked restore unexpectedly rewrote its lockfile.'
        }
    }
    $receipt.lockfilesUnchanged = $true
    $phase = 'source-postflight'
    Assert-ClientBuildSnapshotUnchanged -Before $snapshot -After (Get-ClientBuildSnapshot -RepositoryRoot $repoRoot)
    $receipt.result = 'PASS'
    $receipt.failureStage = $null
    Save-LockedRestoreReceipt
    Write-Host "Locked restore rejected the changed package input and preserved both lockfiles; invocation $invocationId."
} catch {
    if ($receiptReady) {
        $receipt.result = 'FAIL'
        $receipt.failureStage = $phase
        Save-LockedRestoreReceipt
    }
    Write-Error $_ -ErrorAction Continue
    exit 1
} finally { if (Test-Path -LiteralPath $fixture) { Remove-Item -LiteralPath $fixture -Recurse -Force } }
exit 0
