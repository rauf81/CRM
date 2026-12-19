<#
  Installs or updates the CRM Portal on IIS (this machine). Run in an ELEVATED PowerShell:

    powershell -ExecutionPolicy Bypass -File deploy\iis\Install-CrmIis.ps1 `
        -HostName crm.example.com -CertThumbprint <thumbprint> -SqlServer "DESKTOP-VEG6HC3\SQLEXPRESS01"

  Trial WITHOUT a certificate (plain HTTP, not for real use): leave out -CertThumbprint:

    powershell -ExecutionPolicy Bypass -File .\Install-CrmIis.ps1 -HostName localhost -SqlServer "DESKTOP-VEG6HC3\SQLEXPRESS01"

  Running it again with a new package is the update procedure. See README-IIS.md first.
  Secrets are stored as app-pool environment variables; no password is written to any file in the site folder.
#>
param(
    [Parameter(Mandatory)][string]$HostName,
    [string]$CertThumbprint,               # leave out for an HTTP-only trial (insecure)
    [int]$HttpPort = 80,
    [string]$SqlServer,
    [string]$ConnectionString,            # alternative to -SqlServer, e.g. SQL login. Avoid typing passwords on a shared screen.
    [string]$Database = 'CrmPortalDb',
    [string]$SiteName = 'CrmPortal',
    [string]$PoolName = 'CrmPool',
    [string]$PhysicalPath = 'C:\inetpub\crm',
    [string]$PackagePath
)

$ErrorActionPreference = 'Stop'
# Folder of this script ($PSScriptRoot can be empty in some Windows PowerShell sessions)
$here = if ($PSScriptRoot) { $PSScriptRoot } elseif ($MyInvocation.MyCommand.Path) { Split-Path -Parent $MyInvocation.MyCommand.Path } else { (Get-Location).Path }
if (-not $PackagePath) { $PackagePath = Join-Path $here 'package' }

# ---- checks --------------------------------------------------------------------------------------
$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin) { throw 'Run this script in an elevated (Administrator) PowerShell.' }
if (-not (Test-Path (Join-Path $PackagePath 'CrmApi.dll'))) { throw "No package at $PackagePath. Run Build-IisPackage.ps1 first." }
if (-not $ConnectionString -and -not $SqlServer) { throw 'Give -SqlServer (uses Windows login of the app pool) or -ConnectionString.' }
$insecure = [string]::IsNullOrWhiteSpace($CertThumbprint)
if (-not $insecure) {
    $thumb = ($CertThumbprint -replace '\s', '').ToUpper()
    if (-not (Test-Path "Cert:\LocalMachine\My\$thumb")) { throw "Certificate $thumb not found in Cert:\LocalMachine\My." }
} else {
    Write-Warning 'No certificate given: the site will use plain HTTP. Passwords and the login cookie are NOT protected. Trial use only.'
}
$scheme = if ($insecure) { 'http' } else { 'https' }
$origin = if ($insecure -and $HttpPort -ne 80) { "http://${HostName}:$HttpPort" } elseif ($insecure) { "http://$HostName" } else { "https://$HostName" }

# ---- IIS features --------------------------------------------------------------------------------
Write-Host 'Enabling IIS features...'
$features = 'IIS-WebServerRole', 'IIS-WebServer', 'IIS-CommonHttpFeatures', 'IIS-StaticContent', 'IIS-DefaultDocument',
            'IIS-HttpErrors', 'IIS-HttpLogging', 'IIS-RequestFiltering', 'IIS-WebServerManagementTools', 'IIS-ManagementConsole'
foreach ($f in $features) { Enable-WindowsOptionalFeature -Online -FeatureName $f -All -NoRestart | Out-Null }

if (-not (Test-Path 'C:\Program Files\IIS\Asp.Net Core Module\V2\aspnetcorev2.dll')) {
    throw 'The .NET 10 Hosting Bundle is not installed. Install it from Microsoft (see README-IIS.md), then run `iisreset` and this script again.'
}
Import-Module WebAdministration

# ---- files ---------------------------------------------------------------------------------------
New-Item $PhysicalPath -ItemType Directory -Force | Out-Null
$siteExists = Test-Path "IIS:\Sites\$SiteName"
$offline = Join-Path $PhysicalPath 'app_offline.htm'
if ($siteExists) { Set-Content $offline '<html><body><h3>Updating, back in a minute.</h3></body></html>' }   # releases file locks
Start-Sleep -Seconds 2
robocopy $PackagePath $PhysicalPath /MIR /XF app_offline.htm /XD logs /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy failed ($LASTEXITCODE)" }

# ---- application pool ----------------------------------------------------------------------------
if (-not (Test-Path "IIS:\AppPools\$PoolName")) { New-WebAppPool -Name $PoolName | Out-Null }
$pool = "IIS:\AppPools\$PoolName"
Set-ItemProperty $pool -Name managedRuntimeVersion -Value ''                         # No Managed Code
Set-ItemProperty $pool -Name startMode -Value 'AlwaysRunning'                        # the reminder jobs run inside the app
Set-ItemProperty $pool -Name processModel.idleTimeout -Value ([TimeSpan]::Zero)      # never stop when idle
Set-ItemProperty $pool -Name processModel.identityType -Value 'ApplicationPoolIdentity'

icacls $PhysicalPath /grant "IIS AppPool\${PoolName}:(OI)(CI)RX" /T /Q | Out-Null

# ---- environment variables (the pool's settings) -------------------------------------------------
$apphost = 'MACHINE/WEBROOT/APPHOST'
$filter = "system.applicationHost/applicationPools/add[@name='$PoolName']/environmentVariables"
$existing = @{}
foreach ($e in (Get-WebConfiguration -PSPath $apphost -Filter "$filter/add")) { $existing[$e.name] = $e.value }

if (-not $ConnectionString) {
    $ConnectionString = "Server=$SqlServer;Database=$Database;Integrated Security=True;TrustServerCertificate=True;MultipleActiveResultSets=true"
}
# Keep the same signing key on updates so people stay signed in; create a new random one on first install.
$jwtKey = $existing['Jwt__Key']
if (-not $jwtKey) {
    $bytes = New-Object byte[] 48
    [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($bytes)
    $jwtKey = [Convert]::ToBase64String($bytes)
}
$vars = [ordered]@{
    ASPNETCORE_ENVIRONMENT            = 'Production'
    ASPNETCORE_HTTPS_PORT             = if ($insecure) { '' } else { '443' }
    Security__AllowInsecureHttp       = if ($insecure) { 'true' } else { 'false' }
    ConnectionStrings__DefaultConnection = $ConnectionString
    Jwt__Key                          = $jwtKey
    Jwt__Issuer                       = 'CrmApi'
    Jwt__Audience                     = 'CrmPortal'
    Cors__AllowedOrigins__0           = $origin
    ENABLE_LIVE_NOTIFICATIONS         = if ($existing['ENABLE_LIVE_NOTIFICATIONS']) { $existing['ENABLE_LIVE_NOTIFICATIONS'] } else { 'false' }
}
# Keep any extra settings added by hand (SMTP_*, WHATSAPP_*, REMINDER_DAILY_HOUR, ...).
foreach ($k in $existing.Keys) { if (-not $vars.Contains($k)) { $vars[$k] = $existing[$k] } }

Clear-WebConfiguration -PSPath $apphost -Filter $filter
foreach ($k in $vars.Keys) {
    if ([string]::IsNullOrEmpty([string]$vars[$k])) { continue }
    Add-WebConfigurationProperty -PSPath $apphost -Filter $filter -Name '.' -Value @{ name = $k; value = [string]$vars[$k] }
}

# ---- site and bindings ---------------------------------------------------------------------------
if (-not $siteExists) {
    New-Website -Name $SiteName -PhysicalPath $PhysicalPath -ApplicationPool $PoolName -Port $HttpPort -HostHeader $HostName | Out-Null
} else {
    Set-ItemProperty "IIS:\Sites\$SiteName" -Name physicalPath -Value $PhysicalPath
    Set-ItemProperty "IIS:\Sites\$SiteName" -Name applicationPool -Value $PoolName
}
Set-ItemProperty "IIS:\Sites\$SiteName" -Name applicationDefaults.preloadEnabled -Value $true

if (-not $insecure) {
    if (-not (Get-WebBinding -Name $SiteName -Protocol https -HostHeader $HostName -ErrorAction SilentlyContinue)) {
        New-WebBinding -Name $SiteName -Protocol https -Port 443 -HostHeader $HostName -SslFlags 1   # 1 = SNI
    }
    (Get-WebBinding -Name $SiteName -Protocol https -HostHeader $HostName).AddSslCertificate($thumb, 'my')
}

# ---- go ------------------------------------------------------------------------------------------
if (Test-Path $offline) { Remove-Item $offline -Force }
Restart-WebAppPool -Name $PoolName
Start-Website -Name $SiteName -ErrorAction SilentlyContinue

Write-Host ''
Write-Host "Installed. Open $origin"
Write-Host "If this is the first install, create the database login for 'IIS APPPOOL\$PoolName' (README-IIS.md, step 4), then browse to the site."
Write-Host 'Then sign in and change the demo passwords straight away (README-IIS.md, step 6).'
