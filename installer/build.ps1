# Publishes WNDP and packs it into dist\WNDP-Setup-<version>.exe. Needs the .NET 10 SDK and Inno Setup 6.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$project = Join-Path $root 'src\WNDP\WNDP.csproj'
$app = Join-Path $root 'dist\app'
$version = ([xml](Get-Content $project -Raw)).Project.PropertyGroup.Version

$iscc = @("$env:LOCALAPPDATA\Programs", ${env:ProgramFiles(x86)}, $env:ProgramFiles) |
    ForEach-Object { Join-Path $_ 'Inno Setup 6\ISCC.exe' } |
    Where-Object { Test-Path $_ } |
    Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 not found: winget install JRSoftware.InnoSetup' }

if (Test-Path $app) { Remove-Item $app -Recurse -Force }
dotnet publish $project -c Release -o $app -v q -nologo
if ($LASTEXITCODE) { throw 'dotnet publish failed' }
& $iscc /Qp "/DAppVersion=$version" (Join-Path $PSScriptRoot 'wndp.iss')
if ($LASTEXITCODE) { throw 'Inno Setup failed' }
Remove-Item $app -Recurse -Force
