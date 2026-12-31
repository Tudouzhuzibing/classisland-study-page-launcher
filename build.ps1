# Build script for StudyPageLauncher (ASCII only)
# Usage:
#   powershell -ExecutionPolicy Bypass -File .\build.ps1
# Optional environment variable:
#   DOTNET - path to dotnet.exe (default: dotnet from PATH)
$ErrorActionPreference = 'Stop'

$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$Dotnet = $env:DOTNET
if (-not $Dotnet) {
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { $Dotnet = $cmd.Source }
}
if (-not $Dotnet -or -not (Test-Path $Dotnet)) {
    throw 'dotnet not found. Install the .NET SDK (8.0+; .NET 10 SDK recommended) and make sure dotnet is on PATH, or set the DOTNET environment variable.'
}
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$env:DOTNET_NOLOGO = '1'

Write-Host '==> Build plugin' -ForegroundColor Cyan
Push-Location "$Root\StudyPageLauncher"
& $Dotnet build -c Release
if ($LASTEXITCODE -ne 0) { Pop-Location; throw 'build failed' }
Pop-Location

Write-Host '==> Package .cipx' -ForegroundColor Cyan
$Dist = Join-Path $Root 'dist'
if (Test-Path $Dist) { Remove-Item $Dist -Recurse -Force }
New-Item -ItemType Directory -Force -Path $Dist | Out-Null

$Bin = "$Root\StudyPageLauncher\bin\Release\net8.0-windows"
$Tmp = Join-Path $env:TEMP ('cipx-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force -Path $Tmp | Out-Null
foreach ($f in @('StudyPageLauncher.dll', 'StudyPageLauncher.pdb', 'manifest.yml', 'icon.png', 'README.md')) {
    $src = Join-Path $Bin $f
    if (Test-Path $src) { Copy-Item $src (Join-Path $Tmp $f) }
}
$ZipTmp = "$Dist\StudyPageLauncher.cipx.zip"
Compress-Archive -Path (Join-Path $Tmp '*') -DestinationPath $ZipTmp -Force
Remove-Item $Tmp -Recurse -Force
Move-Item $ZipTmp "$Dist\StudyPageLauncher.cipx" -Force
Write-Host "  -> $Dist\StudyPageLauncher.cipx"

# also copy README next to the package for convenience
Copy-Item "$Root\StudyPageLauncher\README.md" "$Dist\README.md" -Force

Write-Host 'Done.' -ForegroundColor Green
