$ErrorActionPreference='Stop'
Push-Location (Split-Path $PSScriptRoot -Parent)
$previous=$env:IV_PROFILE
$clock=[Diagnostics.Stopwatch]::StartNew()
try{
    & .\源码\build.ps1
    & .\源码\build.ps1 -Quick
    $quick=(Resolve-Path '构建\快速验证').Path
    $env:IV_PROFILE=Join-Path $quick 'profile'
    $check=Start-Process -FilePath "$quick\check\ImageViewer.exe" -ArgumentList '--quick' -PassThru
    if(!$check.WaitForExit(9000)){throw '设置测试未完成'}
    $result=Get-Content (Join-Path $env:IV_PROFILE 'result.txt') -Raw
    if($check.ExitCode -or !$result.StartsWith('PASS')){throw $result}
    $result
    $custom=(Get-Content "$env:IV_PROFILE\cache-path.txt" -Raw).Trim()
    $samples=Join-Path $quick 'samples'
    $null=New-Item -ItemType Directory -Path $samples -Force
    if(!(Test-Path "$samples\test.jpg")){
        Add-Type -AssemblyName System.Drawing
        $pic=[Drawing.Bitmap]::new(4000,3000)
        $g=[Drawing.Graphics]::FromImage($pic)
        try{
            $g.Clear([Drawing.Color]::MediumVioletRed)
            $pic.Save("$samples\test.jpg",[Drawing.Imaging.ImageFormat]::Jpeg)
        }finally{$g.Dispose();$pic.Dispose()}
    }
    $app=(Resolve-Path '构建\单文件\ImageViewer\ImageViewer.exe').Path
    if(@(Get-ChildItem (Split-Path $app) -File).Count -ne 1){throw '单文件目录不纯净'}
    & "$quick\StartupProbe.exe" $app $samples first 2 quick 2>$null
    if($LASTEXITCODE -or !(Test-Path "$custom\EBWebView") -or !(Test-Path "$custom\ImageViewerRuntime\*\WebView2Loader.dll")){throw '未通过单文件或缓存位置确认'}
    "PASS  $($clock.Elapsed.TotalSeconds.ToString('0.0')) s"
}finally{$env:IV_PROFILE=$previous;Pop-Location}
