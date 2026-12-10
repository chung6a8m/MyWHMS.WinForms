#Requires -Version 7.2
[CmdletBinding()]
param([string]$ResultsDirectory = 'artifacts/WF-00/locked-restore')
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repoRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$results = [IO.Path]::GetFullPath($ResultsDirectory, $repoRoot)
$fixture = Join-Path ([IO.Path]::GetTempPath()) ('mywhms-lock-check-' + [Guid]::NewGuid().ToString('N'))
$paths = @('global.json', 'NuGet.config', 'Directory.Build.props', 'Directory.Packages.props', 'MyWHMS.WinForms.sln',
    'src/MyWHMS.WinForms/MyWHMS.WinForms.csproj', 'src/MyWHMS.WinForms/packages.lock.json',
    'tests/MyWHMS.Client.Tests/MyWHMS.Client.Tests.csproj', 'tests/MyWHMS.Client.Tests/packages.lock.json')
try {
    New-Item -ItemType Directory -Path $results -Force | Out-Null
    foreach ($path in $paths) {
        $destination = Join-Path $fixture $path
        New-Item -ItemType Directory -Path (Split-Path $destination) -Force | Out-Null
        Copy-Item -LiteralPath (Join-Path $repoRoot $path) -Destination $destination
    }
    $central = Join-Path $fixture 'Directory.Packages.props'
    $before = Get-Content -LiteralPath $central -Raw
    $after = $before.Replace('Include="Serilog" Version="[4.4.2]"', 'Include="Serilog" Version="[4.3.1]"')
    if ($after -eq $before) { throw 'Locked-restore control needs an updated deliberate package delta.' }
    [IO.File]::WriteAllText($central, $after, [Text.UTF8Encoding]::new($true))
    Push-Location $fixture
    try {
        & dotnet restore MyWHMS.WinForms.sln --configfile NuGet.config --locked-mode --verbosity minimal '-p:Platform=x64' '-m:1' 2>&1 |
            Tee-Object -FilePath (Join-Path $results 'negative-console.txt')
        $restoreExit = $LASTEXITCODE
    } finally { Pop-Location }
    $output = Get-Content (Join-Path $results 'negative-console.txt') -Raw
    if ($restoreExit -eq 0 -or $output -notmatch 'NU1004') { throw 'Changed package input was not rejected by the expected locked-restore error NU1004.' }
    foreach ($path in $paths | Where-Object { $_.EndsWith('packages.lock.json') }) {
        if ((Get-FileHash (Join-Path $fixture $path)).Hash -ne (Get-FileHash (Join-Path $repoRoot $path)).Hash) { throw 'Locked restore unexpectedly rewrote its lockfile.' }
    }
    $sourceSha = (& git -C $repoRoot rev-parse HEAD).Trim()
    [ordered]@{ schemaVersion = 1; sourceSha = $sourceSha; utc = [DateTime]::UtcNow.ToString('o'); mutation = 'Serilog [4.4.2] -> [4.3.1] in isolated fixture'; restoreExitCode = $restoreExit; diagnostic = 'NU1004'; lockfilesUnchanged = $true; result = 'PASS' } |
        ConvertTo-Json | Set-Content (Join-Path $results 'locked-restore-receipt.json') -Encoding utf8NoBOM
    Write-Host 'Locked restore rejected the changed package input and preserved both lockfiles.'
} catch { Write-Error $_ -ErrorAction Continue; exit 1 }
finally { if (Test-Path -LiteralPath $fixture) { Remove-Item -LiteralPath $fixture -Recurse -Force } }
exit 0
