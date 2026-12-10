param([switch]$UsePublishedOutput)
$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$version = '0.2.0'
$dotnetVersion = '10.0.16'
$webviewVersion = '158.0.4370.61'
$webviewUrl = 'https://msedge.sf.dl.delivery.mp.microsoft.com/filestreamingservice/files/fb04cb1e-4719-4b6d-adbd-c0733f160944/Microsoft.WebView2.FixedVersionRuntime.158.0.4370.61.x64.cab'
$webviewHash = '46F5D06FA2D0709513F0E92DF5ECE1D95ACD22B2748BB17385BD35E8B0514567'
$project = Join-Path $PSScriptRoot 'src\Floatube\Floatube.csproj'
$cache = Join-Path $PSScriptRoot 'packages\cache'
$downloads = Join-Path $PSScriptRoot 'downloads'
$releaseRoot = Join-Path $PSScriptRoot 'releases'
$assetName = "Floatube-v$version-win-x64-portable"
$output = Join-Path $releaseRoot $assetName
$cab = Join-Path $downloads "Microsoft.WebView2.FixedVersionRuntime.$webviewVersion.x64.cab"
$unpack = Join-Path $downloads "WebView2Fixed-$webviewVersion"
New-Item -ItemType Directory -Force -Path $downloads,$releaseRoot | Out-Null
if (-not (Test-Path -LiteralPath $cab)) { Invoke-WebRequest -Uri $webviewUrl -OutFile $cab }
if ((Get-FileHash -LiteralPath $cab -Algorithm SHA256).Hash -ne $webviewHash) { throw 'WebView2 CAB SHA256 不符。' }
if (-not (Test-Path -LiteralPath $unpack)) {
    New-Item -ItemType Directory -Path $unpack | Out-Null
    expand.exe $cab '-F:*' $unpack | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'WebView2 解壓失敗。' }
}
$engines = @(Get-ChildItem -LiteralPath $unpack -Filter 'msedgewebview2.exe' -Recurse)
if ($engines.Count -ne 1) { throw 'WebView2 Runtime 結構不正確。' }
$signature = Get-AuthenticodeSignature -LiteralPath $engines[0].FullName
if ($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notmatch 'Microsoft Corporation') {
    throw 'WebView2 Microsoft 簽章驗證失敗。'
}
if (-not $UsePublishedOutput) {
    if (Test-Path -LiteralPath $output) { throw "輸出資料夾已存在，避免覆寫：$output" }
    dotnet publish $project -c Release -r win-x64 --self-contained true -p:RuntimeFrameworkVersion=$dotnetVersion -p:PublishTrimmed=false -p:DebugType=None --source 'https://api.nuget.org/v3/index.json' --packages $cache -o $output
    if ($LASTEXITCODE -ne 0) { throw '攜帶版編譯失敗。' }
}
foreach ($required in @('Floatube.exe','Floatube.dll','coreclr.dll','hostfxr.dll','System.Private.CoreLib.dll')) {
    if (-not (Test-Path -LiteralPath (Join-Path $output $required))) { throw "缺少自包含檔案：$required" }
}
if (Test-Path -LiteralPath (Join-Path $output 'Data')) { throw '輸出含本機 Data，拒絕打包。' }
$runtimeOutput = Join-Path $output 'WebView2Runtime'
if (Test-Path -LiteralPath $runtimeOutput) { throw 'Runtime 輸出已存在，避免混入不同版本。' }
Copy-Item -LiteralPath $engines[0].DirectoryName -Destination $runtimeOutput -Recurse
if (-not (Test-Path -LiteralPath (Join-Path $runtimeOutput 'msedgewebview2.exe'))) { throw 'Runtime 複製後結構不正確。' }
$licenses = Join-Path $output 'Licenses'
foreach ($package in @('microsoft.netcore.app.runtime.win-x64','microsoft.windowsdesktop.app.runtime.win-x64')) {
    $source = Join-Path $cache "$package\$dotnetVersion"
    $licenseTarget = Join-Path $licenses $package
    New-Item -ItemType Directory -Force -Path $licenseTarget | Out-Null
    Get-ChildItem -LiteralPath $source -File | Where-Object { $_.Name -match 'LICENSE|THIRD.PARTY.NOTICES' } |
        ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $licenseTarget }
}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'README.md'),(Join-Path $PSScriptRoot 'THIRD-PARTY-NOTICES.md') -Destination $output
$verification = Join-Path $PSScriptRoot "docs\VERIFICATION-v$version.md"
if (Test-Path -LiteralPath $verification) {
    Copy-Item -LiteralPath $verification -Destination (Join-Path $output 'VERIFICATION.md')
}
[ordered]@{
    appVersion = $version
    platform = 'win-x64'
    dotnet = $dotnetVersion
    webview2 = $webviewVersion
    webview2Source = $webviewUrl
    webview2SourceSHA256 = $webviewHash
    selfContained = $true
    bundledWebView2Required = $true
} | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $output 'portable-runtime.json') -Encoding UTF8
$startText = @(
    'Floatube 攜帶版', '',
    '1. 先將整個 ZIP 解壓到家中電腦上的可寫入資料夾。',
    '2. 雙擊 Floatube.exe。',
    '3. 貼上 YouTube 網址並播放。', '',
    '已包含 .NET Desktop Runtime 與 WebView2 Runtime，不用另外安裝。',
    '請保留所有檔案，不能只複製 exe，也不能直接在 ZIP 內執行。',
    'YouTube 播放需要網路。', '',
    '填滿浮動小視窗：標題列 ⛶ 或 YouTube 全螢幕按鈕。',
    '退出填滿：Esc 或右上角「↙ 還原」。',
    '字幕跟隨 YouTube 的 CC 語言與開關。',
    '不透明度：35%～100%；支援左、右、頂、底停靠。', '',
    'Data 資料夾會在首次執行時建立，用來存放自己的設定與播放器快取。'
)
$startText | Set-Content -LiteralPath (Join-Path $output '開始使用.txt') -Encoding UTF8
$zip = Join-Path $releaseRoot "$assetName.zip"
if (Test-Path -LiteralPath $zip) { throw 'ZIP 已存在，避免覆寫。' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($output,$zip,[System.IO.Compression.CompressionLevel]::Optimal,$true)
$hash = Get-FileHash -LiteralPath $zip -Algorithm SHA256
"$($hash.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($zip))" |
    Set-Content -LiteralPath "$zip.sha256" -Encoding ASCII
Write-Host "攜帶版：$zip"
Write-Host "SHA256：$($hash.Hash)"
