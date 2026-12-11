#Requires -Version 7.4
[CmdletBinding()]
param(
    [string]$BackendPublish = (Join-Path $env:LOCALAPPDATA 'MyWHMS/WF02-Fixture/runtime/1ee4ec529bc64f9a910416ca9cad1411/published'),
    [string]$ResultsDirectory = 'artifacts/WF05/live',
    [string]$Method
)
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false

$backendSha = '4609ccafcf424718c17a11169769c552f1392ed1'
$expectedDigest = '1729062b65ba865a07021899e2e13dbd60874ae0781525258f361d3b3440ae86'
$publish = (Resolve-Path -LiteralPath $BackendPublish).Path
$backendDigest = (Get-FileHash -LiteralPath (Join-Path $publish 'MyWHMS.Web.dll')).Hash.ToLowerInvariant()
if ($backendDigest -ne $expectedDigest) { throw 'Unexpected pinned backend assembly digest.' }
$dotnet = (Get-Command dotnet).Source
$sqlLocalDb = (Get-Command SqlLocalDB).Source
$sqlCmd = (Get-Command sqlcmd).Source
$repo = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$fixtureId = [guid]::NewGuid().ToString('N').Substring(0, 10)
$folder = (New-Item -ItemType Directory -Path (Join-Path $ResultsDirectory $fixtureId) -Force).FullName
$instance = "WF05_$fixtureId"
$database = "WF05_FirstFlow_$fixtureId"
$server = "(localdb)\$instance"
$listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
$listener.Start()
try { $url = "http://127.0.0.1:$($listener.LocalEndpoint.Port)" }
finally { $listener.Stop() }
$runtimeConfig = Get-Content -Raw -LiteralPath (Join-Path $publish 'MyWHMS.Web.runtimeconfig.json') | ConvertFrom-Json
$loopbackAccountPermitLimit = 40
$config = @{
    DOTNET_ENVIRONMENT = 'Development'
    ASPNETCORE_ENVIRONMENT = 'Development'
    Data__Default__ConnectionString = "Server=$server;Initial Catalog=$database;Integrated Security=true;Encrypt=false;TrustServerCertificate=true;Connect Timeout=5"
    Data__Default__ProviderName = 'Microsoft.Data.SqlClient'
    StartNodeScripts = ''
    ClamAV__Enabled = 'false'
    AccountRateLimit__PermitLimit = $loopbackAccountPermitLimit.ToString([Globalization.CultureInfo]::InvariantCulture)
    Logging__LogLevel__Default = 'Warning'
    Logging__LogLevel__Serenity__Data = 'Warning'
    UploadSettings__Path = (Join-Path $folder 'upload')
    DataProtection__FolderPath = (Join-Path $folder 'keys')
    SmtpSettings__PickupPath = (Join-Path $folder 'mail')
}
$launch = @{
    FilePath = $dotnet
    Environment = $config
    WorkingDirectory = $publish
    WindowStyle = 'Hidden'
    PassThru = $true
}
foreach ($directory in 'upload', 'keys', 'mail') {
    New-Item -ItemType Directory -Path (Join-Path $folder $directory) | Out-Null
}
$fixtureReceipt = [ordered]@{
    backendSha = $backendSha
    backendAssemblySha256 = $backendDigest
    requestedBackendFrameworks = $runtimeConfig.runtimeOptions.frameworks
    database = $database
    instance = $instance
    endpoint = $url
    method = $Method
    loopbackAccountPermitLimit = $loopbackAccountPermitLimit
    startedUtc = [DateTime]::UtcNow.ToString('o')
    result = 'FAIL'
}
$receiptFile = Join-Path $folder 'fixture-receipt.json'
$fixtureReceipt | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $receiptFile
$app = $null
$migration = $null
$instanceCreated = $false
$trialVariables = @('MYWHMS_WF05_TRIAL_URL', 'MYWHMS_WF05_TRIAL_PASSWORD', 'MYWHMS_WF05_TRIAL_DISPOSABLE')
$savedVariables = @{}
foreach ($key in $trialVariables) { $savedVariables[$key] = [Environment]::GetEnvironmentVariable($key) }
try {
    & $sqlLocalDb create $instance | Out-Null
    if ($LASTEXITCODE) { throw 'Could not create the isolated LocalDB instance.' }
    $instanceCreated = $true
    & $sqlLocalDb start $instance | Out-Null
    if ($LASTEXITCODE) { throw 'Could not start the isolated LocalDB instance.' }
    $fixtureReceipt.localDb = @(& $sqlLocalDb info $instance | Select-String '^Version:' | ForEach-Object { $_.ToString().Trim() })
    $migration = Start-Process @launch -ArgumentList 'MyWHMS.Web.dll', 'migrate' -RedirectStandardOutput (Join-Path $folder 'migration.log') -RedirectStandardError (Join-Path $folder 'migration.err')
    if (!$migration.WaitForExit(120000) -or $migration.ExitCode) { throw 'Pinned backend migration failed.' }

    $password = 'WF05!' + [guid]::NewGuid().ToString('N')
    $salt = [guid]::NewGuid().ToString('N').Substring(0, 5)
    $passwordHash = [Convert]::ToBase64String([Security.Cryptography.SHA512]::HashData([Text.Encoding]::UTF8.GetBytes($password + $salt))).TrimEnd('=')
    # Feed the new fixture credential hash on stdin to keep it out of process command lines.
    @"
SET NOCOUNT ON;
UPDATE dbo.Users SET PasswordHash = '$passwordHash', PasswordSalt = '$salt' WHERE Username = 'admin';
IF @@ROWCOUNT <> 1 THROW 50000, 'Fixture admin missing', 1;
INSERT dbo.UserWarehouseGrant (UserId, WarehouseId, AllWarehouses)
SELECT UserId, NULL, 1 FROM dbo.Users WHERE Username = 'admin';
GO
"@ | & $sqlCmd -S $server -d $database -E -b -l 15 | Out-Null
    if ($LASTEXITCODE) { throw 'Fixture administrator setup failed.' }

    $app = Start-Process @launch -ArgumentList 'MyWHMS.Web.dll', "--urls=$url" -RedirectStandardOutput (Join-Path $folder 'server.log') -RedirectStandardError (Join-Path $folder 'server.err')
    $ready = $false
    for ($attempt = 0; $attempt -lt 50 -and !$app.HasExited; $attempt++) {
        try {
            $reply = Invoke-WebRequest "$url/Account/Login" -NoProxy -ConnectionTimeoutSeconds 1 -OperationTimeoutSeconds 2 -SkipHttpErrorCheck
            if ($reply.StatusCode -eq 200) { $ready = $true; break }
        } catch [System.Net.Http.HttpRequestException], [System.OperationCanceledException] { }
        Start-Sleep -Milliseconds 250
    }
    if (!$ready) { throw 'The isolated loopback backend did not become ready.' }
    $app.Refresh()
    $runtime = @($app.Modules | Where-Object ModuleName -EQ 'coreclr.dll')
    if ($runtime.Count -ne 1) { throw 'Could not identify the running backend CLR.' }
    $fixtureReceipt.backendRuntime = Split-Path (Split-Path $runtime[0].FileName -Parent) -Leaf
    $fixtureReceipt.backendClrFileVersion = $runtime[0].FileVersionInfo.FileVersion

    $env:MYWHMS_WF05_TRIAL_URL = $url
    $env:MYWHMS_WF05_TRIAL_PASSWORD = $password
    $env:MYWHMS_WF05_TRIAL_DISPOSABLE = '1'
    $run = Join-Path $folder 'client'
    $testOptions = @{ Suite = 'FirstFlow'; Configuration = 'Release'; ResultsDirectory = $run }
    if ($Method) { $testOptions.Method = $Method }
    & (Join-Path $repo 'scripts/test/Test-Client.ps1') @testOptions
    if ($LASTEXITCODE -ne 0) { throw 'WF-05 client suite failed.' }
    $fixtureReceipt.result = 'PASS'
} finally {
    foreach ($key in $trialVariables) { [Environment]::SetEnvironmentVariable($key, $savedVariables[$key]) }
    foreach ($process in @($app, $migration)) {
        if ($process -and !$process.HasExited) {
            Stop-Process -Id $process.Id
            if (!$process.WaitForExit(10000)) { $fixtureReceipt.result = 'FAIL' }
        }
    }
    if ($instanceCreated) {
        & $sqlLocalDb stop $instance | Out-Null
        if ($LASTEXITCODE) { $fixtureReceipt.result = 'FAIL' }
    }
    $fixtureReceipt.finishedUtc = [DateTime]::UtcNow.ToString('o')
    $fixtureReceipt | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $receiptFile
    Write-Host "WF-05 fixture receipt at $receiptFile"
}
if ($fixtureReceipt.result -ne 'PASS') { throw 'WF-05 fixture verification or shutdown failed.' }
