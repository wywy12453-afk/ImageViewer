param([switch]$Check,[switch]$Probes,[switch]$Quick)
$ErrorActionPreference='Stop'
& (Join-Path $PSScriptRoot "restore-sdk.ps1")
Push-Location $PSScriptRoot
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$out='..\构建\单文件\ImageViewer'
if($Quick){$out="..\构建\快速验证\check";$flags="/define:CHECK"}elseif($Check){$out="..\构建\自测";$flags="/define:CHECK"}else{$flags="/define:RELEASE"}
New-Item -ItemType Directory -Force $out | Out-Null
$deps=Get-Item lib\Microsoft.Web.WebView2.Core.dll,lib\Microsoft.Web.WebView2.WinForms.dll,lib\WebView2Loader.dll | ForEach-Object {"/resource:lib\$($_.Name),bundle.$($_.Name)"}
$resources=Get-ChildItem ui -File | ForEach-Object {"/resource:ui\$($_.Name),$($_.Name)"}
& "$fx\csc.exe" /nologo /codepage:65001 $flags /win32icon:ImageViewer.ico /unsafe+ /optimize+ /target:winexe /platform:x64 /lib:lib /r:System.Web.Extensions.dll /r:Microsoft.Web.WebView2.Core.dll /r:Microsoft.Web.WebView2.WinForms.dll "/out:$out\ImageViewer.exe" $resources $deps Bundle.cs Viewer.cs Resident.cs FirstFrame.cs ViewerMemory.cs MemorySettings.cs Five.cs ZoomCheck.cs QuickSettings.cs
if($LASTEXITCODE){throw "build failed"}
if($Quick){
    & "$fx\csc.exe" /nologo /codepage:65001 /out:..\构建\快速验证\StartupProbe.exe StartupProbe.cs
    if($LASTEXITCODE){throw "startup probe build failed"}
}
if(!$Check -and !$Probes){Pop-Location;return}
& "$fx\csc.exe" /nologo /codepage:65001 /out:..\构建\Probe.exe Probe.cs
if($LASTEXITCODE){throw "probe failed"}
& "$fx\csc.exe" /nologo /codepage:65001 /out:..\构建\IntegrationTest.exe ImageViewerClient.cs IntegrationTest.cs
if($LASTEXITCODE){throw "integration build failed"}
& "$fx\csc.exe" /nologo /codepage:65001 /out:..\构建\ShadeProbe.exe ShadeProbe.cs
if($LASTEXITCODE){throw "shade probe build failed"}
& "$fx\csc.exe" /nologo /codepage:65001 /out:..\构建\StartupProbe.exe StartupProbe.cs
if($LASTEXITCODE){throw "startup probe build failed"}
& "$fx\csc.exe" /nologo /codepage:65001 /lib:"$fx\WPF" /r:UIAutomationClient.dll /r:UIAutomationTypes.dll /r:WindowsBase.dll /out:..\构建\SettingsProbe.exe SettingsProbe.cs
if($LASTEXITCODE){throw "settings probe build failed"}
Pop-Location
