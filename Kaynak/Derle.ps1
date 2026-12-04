$ErrorActionPreference = 'Stop'
$sourceRoot = $PSScriptRoot
$projectRoot = Split-Path -Parent $sourceRoot
$compilerPath = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compilerPath)) { throw '.NET Framework C# derleyicisi bulunamadı.' }
$outputExe = Join-Path $projectRoot 'NovaControl.exe'
if (Get-Process NovaControl -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $outputExe }) { throw 'NOVA Control açık. Bildirim alanındaki simgesine sağ tıklayıp “Bu oturum için çık”ı seç, sonra tekrar derle.' }
$sources = @('HidControl.cs','WatchState.cs','Program.cs','Interface.cs','Theme.cs','AssemblyInfo.cs','XboxPage.cs','XboxController.cs','Gizleme.cs','Deneme.cs','Profile.cs','SettingsPage.cs','Lang.cs') | ForEach-Object { Join-Path $sourceRoot $_ }
& $compilerPath /nologo /target:winexe /platform:x64 /optimize+ /codepage:65001 /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Xml.dll /r:System.Core.dll /r:Accessibility.dll "/win32icon:$sourceRoot\NovaControl.ico" "/win32manifest:$sourceRoot\app.manifest" "/resource:$sourceRoot\vendor\ViGEmClient.dll,ViGEmClient.x64" "/resource:$sourceRoot\vendor\ViGEmClient-LICENSE.txt,ViGEmClient.License" "/resource:$sourceRoot\vendor\SDL3.dll,SDL3.x64" "/resource:$sourceRoot\vendor\SDL3-LICENSE.txt,SDL3.License" "/out:$projectRoot\NovaControl.exe" @sources
if ($LASTEXITCODE -ne 0) { throw 'Uygulama derlenemedi.' }
Write-Output 'NovaControl.exe hazır.'
