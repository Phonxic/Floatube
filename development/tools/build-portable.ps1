param([switch]$UsePublishedOutput,[string]$WebView2RuntimeSource)
$ErrorActionPreference='Stop'
$dev=Split-Path -Parent $PSScriptRoot
$root=Split-Path -Parent $dev
$project=Join-Path $dev 'src\Floatube\Floatube.csproj'
[xml]$definition=Get-Content -LiteralPath $project -Raw
$version=$definition.SelectSingleNode('/Project/PropertyGroup/Version').InnerText.Trim()
$dotnetVersion='10.0.16';$webVersion='158.0.4370.61'
$runtimeUrl='https://msedge.sf.dl.delivery.mp.microsoft.com/filestreamingservice/files/fb04cb1e-4719-4b6d-adbd-c0733f160944/Microsoft.WebView2.FixedVersionRuntime.158.0.4370.61.x64.cab'
$runtimeHash='46F5D06FA2D0709513F0E92DF5ECE1D95ACD22B2748BB17385BD35E8B0514567'
$cache=Join-Path $dev 'cache\packages'
$builds=Join-Path $dev 'builds';$releases=Join-Path $root 'releases'
$name="Floatube-v$version-win-x64-portable";$bundle=Join-Path $builds $name;$app=Join-Path $bundle '程式檔案'
New-Item -ItemType Directory -Force -Path $builds,$releases|Out-Null
if(-not $UsePublishedOutput){
    if(Test-Path -LiteralPath $bundle){throw "輸出已存在：$bundle"}
    dotnet publish $project -c Release -r win-x64 --self-contained true -p:RuntimeFrameworkVersion=$dotnetVersion -p:PublishTrimmed=false -p:DebugType=None --source 'https://api.nuget.org/v3/index.json' --packages $cache -o $app
    if($LASTEXITCODE -ne 0){throw '自包含程式編譯失敗。'}
}
if(Test-Path -LiteralPath (Join-Path $app 'Data')){throw '不能打包個人 Data。'}
foreach($file in @('Floatube.exe','Floatube.dll','coreclr.dll','hostfxr.dll','System.Private.CoreLib.dll')){
    if(-not(Test-Path -LiteralPath (Join-Path $app $file))){throw "缺少檔案：$file"}
}
if(([Version][Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $app 'Floatube.dll')).FileVersion).ToString(3) -ne $version){throw '程式版號不符。'}
if(-not $WebView2RuntimeSource){
    $downloads=Join-Path $dev 'cache\downloads';New-Item -ItemType Directory -Force -Path $downloads|Out-Null
    $cab=Join-Path $downloads "Microsoft.WebView2.FixedVersionRuntime.$webVersion.x64.cab"
    if(-not(Test-Path -LiteralPath $cab)){Invoke-WebRequest -Uri $runtimeUrl -OutFile $cab}
    if((Get-FileHash -LiteralPath $cab).Hash -ne $runtimeHash){throw 'WebView2 CAB 校驗不符。'}
    $unpack=Join-Path $downloads "WebView2-$webVersion"
    if(-not(Test-Path -LiteralPath $unpack)){
        New-Item -ItemType Directory -Path $unpack|Out-Null
        & expand.exe $cab '-F:*' $unpack|Out-Null
        if($LASTEXITCODE -ne 0){throw '解壓縮 WebView2 失敗。'}
    }
    $engines=@(Get-ChildItem -LiteralPath $unpack -Filter msedgewebview2.exe -Recurse)
    if($engines.Count -ne 1){throw 'WebView2 目錄結構不符。'}
    $WebView2RuntimeSource=$engines[0].DirectoryName
}
$engine=Join-Path $WebView2RuntimeSource 'msedgewebview2.exe'
$signature=Get-AuthenticodeSignature -LiteralPath $engine
if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Microsoft Corporation'){throw 'WebView2 Microsoft 簽章不符。'}
if([Diagnostics.FileVersionInfo]::GetVersionInfo($engine).FileVersion -notlike "$webVersion*"){throw 'WebView2 版號不符。'}
$target=Join-Path $app 'WebView2Runtime'
if(-not(Test-Path -LiteralPath $target)){Copy-Item -LiteralPath $WebView2RuntimeSource -Destination $target -Recurse}
if((Get-FileHash -LiteralPath (Join-Path $target 'msedgewebview2.exe')).Hash -ne (Get-FileHash -LiteralPath $engine).Hash){throw 'WebView2 複製校驗失敗。'}
foreach($package in @('microsoft.netcore.app.runtime.win-x64','microsoft.windowsdesktop.app.runtime.win-x64')){
    $licenses=Join-Path $app ('Licenses\'+$package);New-Item -ItemType Directory -Force -Path $licenses|Out-Null
    Get-ChildItem -LiteralPath (Join-Path $cache "$package\$dotnetVersion") -File|Where-Object{$_.Name -match 'LICENSE|THIRD.PARTY.NOTICES'}|ForEach-Object{Copy-Item -LiteralPath $_.FullName -Destination $licenses}
}
Copy-Item -LiteralPath (Join-Path $root 'README.md'),(Join-Path $dev 'docs\THIRD-PARTY-NOTICES.md') -Destination $app
Copy-Item -LiteralPath (Join-Path $dev 'chrome-extension') -Destination (Join-Path $bundle 'Chrome擴充功能') -Recurse
$sourceRoot=Split-Path -Parent $project
$entries=@(Get-ChildItem -LiteralPath $sourceRoot -Recurse -File|Where-Object{$_.FullName -notmatch '[\\/]bin[\\/]|[\\/]obj[\\/]'}|Sort-Object FullName|ForEach-Object{$relative=$_.FullName.Substring($sourceRoot.Length+1).Replace('\','/');$hash=(Get-FileHash -LiteralPath $_.FullName).Hash.ToLowerInvariant();"$relative=$hash"})
$sha=[Security.Cryptography.SHA256]::Create()
try{$fingerprint=[Convert]::ToHexString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($entries -join [char]10)))).ToLowerInvariant()}finally{$sha.Dispose()}
[ordered]@{appVersion=$version;buildUtc=(Get-Date).ToUniversalTime().ToString('o');sourceFingerprintSHA256=$fingerprint;binaryVersionVerified=$true;platform='win-x64';dotnet=$dotnetVersion;webview2=$webVersion;webview2Source=$runtimeUrl;webview2SourceSHA256=$runtimeHash;selfContained=$true;bundledWebView2Required=$true}|ConvertTo-Json|Set-Content -LiteralPath (Join-Path $app 'portable-runtime.json') -Encoding UTF8
@("Floatube v$version 攜帶版",'', '完整解壓 ZIP，再雙擊 Floatube.exe。','請保留程式檔案與 Chrome擴充功能資料夾。','已包含 .NET 和 WebView2；播放 YouTube 需網路。','填滿小視窗時，控制列位於影片外側；字幕可使用播放器的 CC。','設定及快取會存放在程式檔案\Data。','Chrome 首次使用請看 Chrome擴充功能\安裝說明.txt。')|Set-Content -LiteralPath (Join-Path $bundle '開始使用.txt') -Encoding UTF8
& (Join-Path $PSScriptRoot 'build-launcher.ps1') -Output (Join-Path $bundle 'Floatube.exe')
$zip=Join-Path $releases ($name+'.zip')
if(Test-Path -LiteralPath $zip){throw 'ZIP 已存在。'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::CreateFromDirectory($bundle,$zip,[IO.Compression.CompressionLevel]::Optimal,$true)
$hash=(Get-FileHash -LiteralPath $zip).Hash.ToLowerInvariant()
"$hash  $([IO.Path]::GetFileName($zip))"|Set-Content -LiteralPath ($zip+'.sha256') -Encoding ASCII
Write-Host "攜帶版：$zip"
Write-Host "SHA256：$hash"
