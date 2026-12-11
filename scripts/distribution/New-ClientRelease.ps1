#Requires -Version 7.2
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$PackageDirectory,
    [Parameter(Mandatory)][string]$BuildReceipt,
    [Parameter(Mandatory)][string]$Archive,
    [uri]$PackageUri
)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../common/BuildInputs.ps1')

$package = (Resolve-Path -LiteralPath $PackageDirectory).Path
$build = Get-Content -LiteralPath $BuildReceipt -Raw | ConvertFrom-Json
[void](Assert-ClientPackageBuildIdentity -Build $build -PackageDirectory $package)
if (!$build.lockedRestore -or $build.configuration -ne 'Release') { throw 'A locked Release package is required.' }
$target = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Archive)
if ($target.StartsWith($package.TrimEnd('\') + '\', [StringComparison]::OrdinalIgnoreCase)) {
    throw 'Place the output archive outside the staged build directory.'
}
$feed = "$target.feed.json"
if (Test-Path -LiteralPath $feed) { throw 'Catalog destination already exists.' }
if (!$PackageUri) { $PackageUri = [uri]::new($target) }
$exe = Join-Path $package 'MyWHMS.WinForms.exe'
$metadata = [ordered]@{
    Product = 'MyWHMS.WinForms'; Architecture = 'x64'; Version = [Reflection.AssemblyName]::GetAssemblyName($exe).Version.ToString()
    BackendRevision = '4609ccafcf424718c17a11169769c552f1392ed1'
}

$output = [IO.File]::Open($target, 'CreateNew')
try {
    $zip = [IO.Compression.ZipArchive]::new($output, 'Create', $true)
    try {
        foreach ($file in $build.appOutput.files) {
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, (Join-Path $package $file.path), $file.path)
        }
        $writer = [IO.StreamWriter]::new($zip.CreateEntry('release.json').Open())
        try { $writer.Write(($metadata | ConvertTo-Json -Compress)) }
        finally { $writer.Dispose() }
    } finally { $zip.Dispose() }
} finally { $output.Dispose() }

$catalog = [ordered]@{ SchemaVersion = 1; PackageUri = $PackageUri.AbsoluteUri
    Sha256 = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash.ToLowerInvariant() }
foreach ($item in $metadata.GetEnumerator()) { $catalog.Add($item.Key, $item.Value) }
$catalog | ConvertTo-Json | Set-Content -LiteralPath $feed -Encoding utf8NoBOM
[pscustomobject]@{
    Archive = $target; Catalog = $feed; Version = $metadata.Version; Sha256 = $catalog.Sha256
    Source = $build.sourceSha; Build = $build.buildId; Backend = $metadata.BackendRevision
}
