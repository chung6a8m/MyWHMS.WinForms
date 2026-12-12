[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$RendererArchive,
    [string]$OutputDirectory,
    [switch]$UpdateManifest
)

$ErrorActionPreference = 'Stop'
$icons = Join-Path $PSScriptRoot '../../src/MyWHMS.WinForms/Resources/Icons'
$manifest = Join-Path $icons 'icons.manifest.json'
$settings = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
if (!$OutputDirectory) { $OutputDirectory = Join-Path $icons 'Generated' }
if ((Get-FileHash -LiteralPath $RendererArchive -Algorithm SHA256).Hash -ne $settings.renderer.archiveSha256) {
    throw "Expected the pinned Windows x64 renderer archive from $($settings.renderer.archiveUrl)."
}

$temporary = New-Item -ItemType Directory (Join-Path ([IO.Path]::GetTempPath()) ("mywhms-icons-" + [guid]::NewGuid().ToString('N')))
try {
    $module = Join-Path $temporary.FullName 'package/resvgjs.win32-x64-msvc.node'
    tar -xf $RendererArchive -C $temporary.FullName 'package/resvgjs.win32-x64-msvc.node'
    if ($LASTEXITCODE -ne 0) { throw 'Could not extract the verified renderer.' }

    node (Join-Path $PSScriptRoot 'render-icons.js') $module $manifest $OutputDirectory ([bool]$UpdateManifest).ToString()
    if ($LASTEXITCODE -ne 0) { throw 'Icon export failed.' }
}
finally {
    if (Test-Path -LiteralPath $module) { Remove-Item -LiteralPath $module }
    $moduleDirectory = Join-Path $temporary.FullName 'package'
    if (Test-Path -LiteralPath $moduleDirectory) { [IO.Directory]::Delete($moduleDirectory) }
    [IO.Directory]::Delete($temporary.FullName)
}
