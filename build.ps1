<#
.SYNOPSIS
  Tests, publishes and packages Simple Photo Importer on Windows.
.EXAMPLE
  ./build.ps1                       # x64 installer
  ./build.ps1 -Arch arm64 -Version 1.2.0
#>
param(
    [ValidateSet('x64', 'arm64')] [string] $Arch = 'x64',
    [string] $Version = '1.0.0',
    [switch] $SkipInstaller
)

$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot

$platform = if ($Arch -eq 'arm64') { 'ARM64' } else { 'x64' }
$publishDir = "artifacts/publish/win-$Arch"

dotnet test tests/PhotoImporter.Core.Tests -c Release
if ($LASTEXITCODE) { throw 'Tests failed.' }

if (Test-Path $publishDir) { Remove-Item $publishDir -Recurse -Force }
dotnet publish src/PhotoImporter.App -c Release -r "win-$Arch" -p:Platform=$platform -p:Version=$Version -o $publishDir
if ($LASTEXITCODE) { throw 'Publish failed.' }

# The app's resource index holds all compiled XAML; without it the app starts and immediately fails to open its window.
if (-not (Test-Path "$publishDir/PhotoImporter.pri")) { throw "Publish output is missing PhotoImporter.pri (compiled XAML)." }

if ($SkipInstaller) { return }

$iscc = Get-Command iscc -ErrorAction SilentlyContinue
$isccPath = if ($iscc) { $iscc.Source } else { "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" }
if (-not (Test-Path $isccPath)) { throw 'Inno Setup 6 not found. Install it with: winget install JRSoftware.InnoSetup' }

& $isccPath "/DArch=$Arch" "/DAppVersion=$Version" installer/PhotoImporter.iss
if ($LASTEXITCODE) { throw 'Installer build failed.' }
