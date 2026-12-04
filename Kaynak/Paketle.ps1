$ErrorActionPreference = 'Stop'
# Builds NovaControl.exe, then the setup and the portable zip into ..\Yayin
$sourceRoot = $PSScriptRoot
$projectRoot = Split-Path -Parent $sourceRoot
& (Join-Path $sourceRoot 'Derle.ps1')

$iscc = @("$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe") |
    Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 bulunamadı (winget install JRSoftware.InnoSetup).' }
foreach ($driver in 'ViGEmBus_1.22.0_x64_x86_arm64.exe', 'HidHide_1.5.230_x64.exe') {
    if (-not (Test-Path -LiteralPath (Join-Path $sourceRoot "Setup\surucu\$driver"))) { throw "Setup\surucu\$driver eksik." }
}

$output = Join-Path $projectRoot 'Yayin'
New-Item -ItemType Directory -Force $output | Out-Null
& $iscc /Q (Join-Path $sourceRoot 'Setup\NovaControl.iss')
if ($LASTEXITCODE -ne 0) { throw 'Setup derlenemedi.' }

$version = (Get-Item (Join-Path $projectRoot 'NovaControl.exe')).VersionInfo
$short = "$($version.FileMajorPart).$($version.FileMinorPart)" + $(if ($version.FileBuildPart -gt 0) { ".$($version.FileBuildPart)" } else { '' })
$stage = Join-Path $env:TEMP "NovaControl-Portable-$short"
if (Test-Path $stage) { Remove-Item -Recurse -Force $stage }
New-Item -ItemType Directory -Force (Join-Path $stage 'Lisanslar') | Out-Null
Copy-Item (Join-Path $projectRoot 'NovaControl.exe'), (Join-Path $projectRoot 'Kullanim.txt'), (Join-Path $projectRoot 'Usage.txt') $stage
Copy-Item (Join-Path $sourceRoot 'vendor\*-LICENSE.txt') (Join-Path $stage 'Lisanslar')
Copy-Item (Join-Path $projectRoot 'LICENSE') (Join-Path $stage 'Lisanslar\NovaControl-LICENSE.txt')
$zip = Join-Path $output "NovaControl-Portable-$short.zip"
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path (Join-Path $stage '*') -DestinationPath $zip
Remove-Item -Recurse -Force $stage
Get-ChildItem $output | ForEach-Object { '{0}  {1:N1} MB' -f $_.Name, ($_.Length / 1MB) }
