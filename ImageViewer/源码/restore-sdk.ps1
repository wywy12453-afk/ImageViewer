$ErrorActionPreference='Stop'
$version='1.0.3856.49'
$package="microsoft.web.webview2.$version.nupkg"
$expected='BC0F76EB911B569838DC4AA8F8D325269B966BEDB592863D26211AEF3A099F1A'
$folder=Join-Path $PSScriptRoot '..\构建\依赖'
$cache=Join-Path $folder $package
$lib=Join-Path $PSScriptRoot 'lib'
$files=[ordered]@{
    'lib/net462/Microsoft.Web.WebView2.Core.dll'='8219A3135436C147F8EB02FB831E99596103EEBC18B6D7B794CA93F4C67018A2'
    'lib/net462/Microsoft.Web.WebView2.WinForms.dll'='C48F8D729DC531288D2C53A6241EFFE7922ED1B947850B2442008A945C098C48'
    'runtimes/win-x64/native/WebView2Loader.dll'='EB5335EDEAA6F2122C044E82AAB2351DC8C9B4E0FE5E578C71922FB61BE285E7'
}
function Test-ViewerSdkFile([string]$path,[string]$hash){
    return (Test-Path -LiteralPath $path -PathType Leaf) -and ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -eq $hash)
}
$missing=@($files.Keys | Where-Object {!(Test-ViewerSdkFile (Join-Path $lib ([IO.Path]::GetFileName($_))) $files[$_])})
if(!$missing.Count){return}
$null=New-Item -ItemType Directory -Path $folder,$lib -Force
if(!(Test-ViewerSdkFile $cache $expected)){
    $url="https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/$package"
    Write-Host "Downloading $url"
    $tmp=$cache+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
    try{
        Invoke-WebRequest -Uri $url -OutFile $tmp -TimeoutSec 90
        if(!(Test-ViewerSdkFile $tmp $expected)){throw 'WebView2 SDK 校验失败。'}
        Move-Item -LiteralPath $tmp -Destination $cache -Force
    }finally{if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp}}
}
$archive=[IO.Compression.ZipFile]::OpenRead($cache)
try{
    foreach($entry in $missing){
        $dest=Join-Path $lib ([IO.Path]::GetFileName($entry))
        [IO.Compression.ZipFileExtensions]::ExtractToFile($archive.GetEntry($entry),$dest,$true)
        if(!(Test-ViewerSdkFile $dest $files[$entry])){throw "校验失败 $entry"}
    }
}finally{$archive.Dispose()}
