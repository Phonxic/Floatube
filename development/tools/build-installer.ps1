param([string]$Compiler,[switch]$UseStagedPayload)
$ErrorActionPreference='Stop'
$developmentRoot=Split-Path -Parent $PSScriptRoot
$projectRoot=Split-Path -Parent $developmentRoot
[xml]$project=Get-Content -LiteralPath (Join-Path $developmentRoot 'src\Floatube\Floatube.csproj') -Raw
$version=$project.SelectSingleNode('/Project/PropertyGroup/Version').InnerText.Trim()
$zip=Join-Path $projectRoot "releases\Floatube-v$version-win-x64-portable.zip"
$stage=Join-Path $developmentRoot "builds\installer-payload-v$version"
if(-not $Compiler){$Compiler=Join-Path $developmentRoot 'cache\installer-tools\InnoSetup6\ISCC.exe'}
if(-not(Test-Path -LiteralPath $Compiler)){throw '找不到 Inno Setup 編譯器。'}
$zipHash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
$expected=((Get-Content -LiteralPath "$zip.sha256" -Raw).Trim() -split '\s+')[0]
if($zipHash -ne $expected){throw '攜帶版 ZIP 校驗不符。'}
if((Test-Path -LiteralPath $stage) -and -not $UseStagedPayload){throw '安裝檔暫存資料夾已存在，停止避免混入舊檔。'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
if(-not $UseStagedPayload){[IO.Compression.ZipFile]::ExtractToDirectory($zip,$stage)}
$payload=Join-Path $stage "Floatube-v$version-win-x64-portable"
if(Test-Path -LiteralPath (Join-Path $payload '程式檔案\Data')){throw '安裝內容含個人資料。'}
$metadata=Get-Content -LiteralPath (Join-Path $payload '程式檔案\portable-runtime.json') -Raw -Encoding UTF8|ConvertFrom-Json
if($metadata.appVersion -ne $version -or -not $metadata.selfContained){throw '攜帶版版本不符。'}
Copy-Item -LiteralPath (Join-Path $developmentRoot 'installer\installer-start.txt') -Destination (Join-Path $payload '開始使用.txt')
Copy-Item -LiteralPath (Join-Path $developmentRoot 'installer\installer-chrome.txt') -Destination (Join-Path $payload 'Chrome擴充功能\安裝說明.txt')
$output=Join-Path $projectRoot "releases\Floatube-v$version-win-x64-Setup.exe"
if(Test-Path -LiteralPath $output){throw '安裝檔已存在，停止避免覆寫。'}
& $Compiler /Qp ("/DAppVersion="+$version) ("/DPayloadDir="+$payload) ("/DReleaseDir="+(Join-Path $projectRoot 'releases')) (Join-Path $developmentRoot 'installer\Floatube.iss')
if($LASTEXITCODE -ne 0){throw '安裝檔編譯失敗。'}
$hash=(Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  $([IO.Path]::GetFileName($output))"|Set-Content -LiteralPath "$output.sha256" -Encoding ASCII
[ordered]@{appVersion=$version;sourceZIP=$zip;sourceZIPSHA256=$zipHash;installer=$output;installerSHA256=$hash;builtUtc=(Get-Date).ToUniversalTime().ToString('o')}|ConvertTo-Json|
    Set-Content -LiteralPath (Join-Path $developmentRoot "verification\reports\installer-build-v$version.json") -Encoding UTF8
Write-Host "安裝檔：$output"
Write-Host "SHA256：$hash"
