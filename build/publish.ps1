# Tek dosyalık, kendi çalışma zamanını içeren Windows x64 sürümü üretir.
#   ./build/publish.ps1            → artifacts/MonitorTools-win-x64.exe
#   ./build/publish.ps1 -Version 2.1.0
param(
    [string]$Version
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src/MonitorTools/MonitorTools.csproj'
$out = Join-Path $root 'artifacts'

$props = @('-c', 'Release', '-r', 'win-x64', '-o', (Join-Path $out 'publish'))
if ($Version) { $props += "-p:Version=$Version" }

dotnet test (Join-Path $root 'MonitorTools.sln') -c Release
if ($LASTEXITCODE -ne 0) { throw 'Testler başarısız.' }

dotnet publish $project @props
if ($LASTEXITCODE -ne 0) { throw 'Yayın başarısız.' }

$exe = Join-Path $out 'MonitorTools-win-x64.exe'
Copy-Item (Join-Path $out 'publish/MonitorTools.exe') $exe -Force
$hash = (Get-FileHash $exe -Algorithm SHA256).Hash.ToLowerInvariant()
Set-Content -Path "$exe.sha256" -Value "$hash  MonitorTools-win-x64.exe" -NoNewline
Write-Host "Hazır: $exe"
Write-Host "SHA-256: $hash"
