# Publishes WNDP and packs it into dist\WNDP-Setup-<version>.exe and dist\WNDP-Portable-<version>.zip.
# Needs the .NET 10 SDK and, for the setup, Inno Setup 6.
param([switch]$PortableOnly)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src\WNDP\WNDP.csproj'
$app = Join-Path $root 'dist\app'
$version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version

$iscc = @("$env:LOCALAPPDATA\Programs", ${env:ProgramFiles(x86)}, $env:ProgramFiles) |
    ForEach-Object { Join-Path $_ 'Inno Setup 6\ISCC.exe' } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
if (-not $iscc -and -not $PortableOnly) { throw 'Inno Setup 6 not found: winget install JRSoftware.InnoSetup' }

if (Test-Path $app) { Remove-Item $app -Recurse -Force }
dotnet publish $project -c Release -o $app -v q -nologo
if ($LASTEXITCODE) { throw 'dotnet publish failed' }
if (-not $PortableOnly) {
    & $iscc /Qp "/DAppVersion=$version" (Join-Path $PSScriptRoot 'wndp.iss')
    if ($LASTEXITCODE) { throw 'Inno Setup failed' }
}

# The portable copy is the same files plus the marker that keeps settings and logs next to WNDP.exe.
$portable = Join-Path $root 'dist\WNDP-Portable'
if (Test-Path $portable) { Remove-Item $portable -Recurse -Force }
Rename-Item $app $portable
Set-Content (Join-Path $portable 'portable.txt') 'Settings and logs are kept in the Data folder next to WNDP.exe.'
Compress-Archive -Path $portable -DestinationPath (Join-Path $root "dist\WNDP-Portable-$version.zip") -Force
Remove-Item $portable -Recurse -Force
