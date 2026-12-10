#Requires -Version 7.2
[CmdletBinding()]
param([Parameter(Mandatory)][string]$ApplicationDirectory)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../common/BuildInputs.ps1')
try {
    # Read an existing owned output only; no build, native execution or fixture files are created.
    $inventory = Get-ClientFileInventory -Directory $ApplicationDirectory
    if ($inventory.files.Count -eq 0) { throw 'The inventory regression requires a real nonempty application output.' }
    $roundTrip = $inventory | ConvertTo-Json -Depth 8 | ConvertFrom-Json
    if ((Get-ClientFileInventorySha256 -Files @($roundTrip.files)) -ne $inventory.sha256) {
        throw 'Inventory identity changed when dictionaries became JSON objects.'
    }
    $reversed = @($inventory.files)
    [array]::Reverse($reversed)
    if ((Get-ClientFileInventorySha256 -Files $reversed) -ne $inventory.sha256) {
        throw 'Inventory identity depends on filesystem enumeration order.'
    }
    $roundTrip.files[0].length += 1
    if ((Get-ClientFileInventorySha256 -Files @($roundTrip.files)) -eq $inventory.sha256) {
        throw 'Inventory identity did not detect changed file metadata.'
    }
    Write-Host "Inventory helpers passed: files=$($inventory.files.Count) sha256=$($inventory.sha256); JSON round-trip and enumeration order preserve identity; changed length is rejected."
} catch { Write-Error $_ -ErrorAction Continue; exit 1 }
exit 0
