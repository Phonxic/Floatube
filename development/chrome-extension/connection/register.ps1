param([switch]$Uninstall)
$ErrorActionPreference = 'Stop'
$chromeRoot = Split-Path -Parent $PSScriptRoot
$bundle = Split-Path -Parent $chromeRoot
$player = Join-Path $bundle '程式檔案\Floatube.exe'
$manifestFile = Join-Path $PSScriptRoot 'com.floatube.player.json'
$key = 'HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.floatube.player'
if ($Uninstall) {
    if (Test-Path -LiteralPath $key) {
        if ((Get-Item -LiteralPath $key).GetValue('') -ne $manifestFile) {
            throw '目前連接指向另一份 Floatube，未移除。請從該資料夾執行移除連接。'
        }
        Remove-Item -LiteralPath $key
    }
    Write-Host '已移除此份 Floatube 的 Chrome 連接；程式與個人設定保留。'
    exit 0
}
if (-not (Test-Path -LiteralPath $player)) { throw '找不到程式檔案\Floatube.exe。請完整解壓縮新版 ZIP。' }
$version = [Version]([Diagnostics.FileVersionInfo]::GetVersionInfo((Join-Path $bundle '程式檔案\Floatube.dll')).FileVersion)
if ($version -lt [Version]'0.3.1.0') { throw '需要 Floatube 0.3.1 或更新版。' }
$extension = Get-Content -LiteralPath (Join-Path $chromeRoot 'extension\manifest.json') -Raw -Encoding UTF8 | ConvertFrom-Json
$sha = [Security.Cryptography.SHA256]::Create()
try { $digest = $sha.ComputeHash([Convert]::FromBase64String($extension.key)) } finally { $sha.Dispose() }
$hex = [BitConverter]::ToString($digest[0..15]).Replace('-','').ToLowerInvariant()
$id = -join ($hex.ToCharArray() | ForEach-Object { [char](97 + [Convert]::ToInt32([string]$_,16)) })
if (Test-Path -LiteralPath $key) {
    $previous = (Get-Item -LiteralPath $key).GetValue('')
    if ($previous -and $previous -ne $manifestFile) {
        [ordered]@{previous=$previous;replacement=$manifestFile;date=(Get-Date).ToString('o')} |
            ConvertTo-Json | Set-Content -LiteralPath (Join-Path $PSScriptRoot ('previous-registration-'+(Get-Date -Format 'yyyyMMdd-HHmmss')+'.json')) -Encoding UTF8
    }
}
[ordered]@{name='com.floatube.player';description='Floatube YouTube desktop player';path=$player;type='stdio';allowed_origins=@("chrome-extension://$id/")} |
    ConvertTo-Json | Set-Content -LiteralPath $manifestFile -Encoding UTF8
New-Item -Path $key -Force | Out-Null
Set-Item -LiteralPath $key -Value $manifestFile
Write-Host 'Floatube 連接設定完成。'
Write-Host "Chrome 擴充功能 ID：$id"
Write-Host '請在 chrome://extensions 開啟開發人員模式，再載入下列資料夾：'
Write-Host (Join-Path $chromeRoot 'extension')
