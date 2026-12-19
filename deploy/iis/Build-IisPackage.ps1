<#
  Builds the folder that gets copied to IIS: the published API plus the built Angular app in wwwroot.
  Run from anywhere:  powershell -File deploy\iis\Build-IisPackage.ps1
  Output: deploy\iis\package   (git-ignored)
#>
param([string]$Output)

$ErrorActionPreference = 'Stop'
# Folder of this script ($PSScriptRoot can be empty in some Windows PowerShell sessions)
$here = if ($PSScriptRoot) { $PSScriptRoot } elseif ($MyInvocation.MyCommand.Path) { Split-Path -Parent $MyInvocation.MyCommand.Path } else { (Get-Location).Path }
if (-not $Output) { $Output = Join-Path $here 'package' }
$root = (Resolve-Path (Join-Path $here '..\..')).Path

if (Test-Path $Output) { Remove-Item $Output -Recurse -Force }

Write-Host '1/3 Building the Angular app...'
Push-Location (Join-Path $root 'frontend')
try {
    npm ci
    if ($LASTEXITCODE -ne 0) { throw 'npm ci failed' }
    npx ng build --configuration production
    if ($LASTEXITCODE -ne 0) { throw 'ng build failed' }
} finally { Pop-Location }

Write-Host '2/3 Publishing the API (Release)...'
dotnet publish (Join-Path $root 'backend\CrmApi\CrmApi.csproj') -c Release -o $Output --nologo
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }

Write-Host '3/3 Adding the Angular files and removing local settings...'
$browser = Join-Path $root 'frontend\dist\frontend\browser'
if (-not (Test-Path (Join-Path $browser 'index.html'))) { throw "Angular build not found at $browser" }
Copy-Item $browser (Join-Path $Output 'wwwroot') -Recurse -Force

# Local settings files hold real passwords and must never go to the server; the server uses environment variables.
foreach ($f in 'appsettings.json', 'appsettings.Development.json', 'appsettings.Example.json') {
    $p = Join-Path $Output $f
    if (Test-Path $p) { Remove-Item $p -Force }
}

$leak = Get-ChildItem $Output -Recurse -File | Select-String -Pattern 'Password=' -List -ErrorAction SilentlyContinue |
        Where-Object { $_.Path -notmatch '\.dll$|\.pdb$' }
if ($leak) { throw "A file in the package contains 'Password=': $($leak.Path)" }

Write-Host "Done. Package: $Output"
