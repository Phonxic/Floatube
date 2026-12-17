$ErrorActionPreference='Stop'
$dev='D:\Floatube\development'
$setup='D:\Floatube\releases\Floatube-v0.3.4-win-x64-Setup.exe'
$install=Join-Path $dev 'verification\installer 測試\Floatube'
$reports=Join-Path $dev 'verification\reports'
$appKey='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\Phonxic.Floatube_is1'
$nativeKey='HKCU:\Software\Google\Chrome\NativeMessagingHosts\com.floatube.player'
$group=Join-Path ([Environment]::GetFolderPath('Programs')) 'Floatube'
$desktopLink=Join-Path ([Environment]::GetFolderPath('Desktop')) 'Floatube.lnk'
$results=[Collections.Generic.List[object]]::new()
function Check([string]$Name,[bool]$Pass){
    $results.Add([ordered]@{name=$Name;pass=$Pass})
    if(-not $Pass){throw $Name}
}
function RunPackage([string]$Executable,[string[]]$Arguments){
    $info=[Diagnostics.ProcessStartInfo]::new()
    $info.FileName=$Executable;$info.UseShellExecute=$false;$info.WindowStyle='Hidden'
    foreach($argument in $Arguments){$info.ArgumentList.Add($argument)}
    $process=[Diagnostics.Process]::Start($info)
    $timer=[Diagnostics.Stopwatch]::StartNew()
    while(-not $process.WaitForExit(1000)){if($timer.Elapsed.TotalMinutes -gt 5){throw '安裝／移除程序逾時。'}}
    if($process.ExitCode -ne 0){throw "程序回傳錯誤：$($process.ExitCode)"}
}
if((Test-Path -LiteralPath $appKey) -or (Test-Path -LiteralPath $group) -or (Test-Path -LiteralPath $install)){throw '測試位置或正式安裝已存在，停止避免覆寫。'}
$nativeBefore=if(Test-Path -LiteralPath $nativeKey){(Get-Item -LiteralPath $nativeKey).GetValue('')}else{''}
$desktopBefore=if(Test-Path -LiteralPath $desktopLink){(Get-FileHash -LiteralPath $desktopLink).Hash}else{''}
$uninstall=Join-Path $install '程式檔案\Uninstall\unins000.exe'
$cleaned=$false
try{
    RunPackage $setup @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/LANG=chinesetraditional','/TASKS=nativebridge',('/DIR='+$install),('/LOG='+(Join-Path $reports 'installer-first-install-v0.3.4.log')))
    Check 'per-user uninstall entry created' (Test-Path -LiteralPath $appKey)
    $entry=Get-ItemProperty -LiteralPath $appKey
    Check 'installed version and custom Chinese-space location' ($entry.DisplayVersion -eq '0.3.4' -and $entry.InstallLocation.TrimEnd('\') -eq $install)
    Check 'uninstaller stored away from launcher' (Test-Path -LiteralPath $uninstall)
    $shortcut=(New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path $group 'Floatube.lnk'))
    Check 'start menu shortcut targets launcher' ($shortcut.TargetPath -eq (Join-Path $install 'Floatube.exe'))
    Check 'existing desktop shortcut preserved when task disabled' ((Get-FileHash -LiteralPath $desktopLink).Hash -eq $desktopBefore)
    $manifestPath=(Get-Item -LiteralPath $nativeKey).GetValue('')
    $expected=Join-Path $install 'Chrome擴充功能\connection\com.floatube.player.json'
    Check 'native connection registered to installed copy' ($manifestPath -eq $expected)
    $manifest=Get-Content -LiteralPath $manifestPath -Raw -Encoding UTF8|ConvertFrom-Json
    Check 'native manifest has Unicode executable path and exact allowed origin' ($manifest.path -eq (Join-Path $install '程式檔案\Floatube.exe') -and $manifest.allowed_origins[0] -eq 'chrome-extension://dklehebgcmjkpfckijndndmoahdokddc/')
    # Reinstall before launching the runtime: validates the upgrade path and
    # that it does not overwrite the saved previous Chrome registration.
    RunPackage $setup @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART','/SP-','/LANG=chinesetraditional','/TASKS=nativebridge',('/DIR='+$install),('/LOG='+(Join-Path $reports 'installer-reinstall-v0.3.4.log')))
    Check 'same-location reinstall succeeds' (Test-Path -LiteralPath $uninstall)
    $payload=Join-Path $dev 'builds\installer-payload-v0.3.4\Floatube-v0.3.4-win-x64-portable'
    $count=0
    foreach($file in Get-ChildItem -LiteralPath $payload -Recurse -File){
        $relative=$file.FullName.Substring($payload.Length+1)
        $installed=Join-Path $install $relative
        if(-not(Test-Path -LiteralPath $installed) -or (Get-FileHash -LiteralPath $installed).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash){throw "安裝檔案比對不符：$relative"}
        $count++
    }
    Check 'all installed files match verified installer staging' ($count -gt 100)
    foreach($mode in @('--self-test','--self-test-fill-close')){
        $info=[Diagnostics.ProcessStartInfo]::new()
        $info.FileName=Join-Path $install 'Floatube.exe';$info.UseShellExecute=$false;$info.ArgumentList.Add($mode)
        $info.Environment['DOTNET_ROOT']='D:\Floatube\development\builds\missing-dotnet'
        $info.Environment['DOTNET_ROOT_X64']=$info.Environment['DOTNET_ROOT']
        $process=[Diagnostics.Process]::Start($info)
        if(-not $process.WaitForExit(45000) -or $process.ExitCode -ne 0){throw '安裝後播放器檢查失敗。'}
    }
    $selftest=Join-Path $install '程式檔案\Data\self-test.json'
    $tests=@(Get-Content -LiteralPath $selftest -Raw|ConvertFrom-Json)
    Check 'installed player passes 51 checks using bundled runtimes' ($tests.Count -eq 51 -and @($tests|Where-Object{-not $_.pass}).Count -eq 0)
    Copy-Item -LiteralPath $selftest -Destination (Join-Path $reports 'installer-player-self-test-v0.3.4.json')
    $close=Get-Content -LiteralPath (Join-Path $install '程式檔案\Data\fill-close-test.json') -Raw|ConvertFrom-Json
    Check 'installed external toolbar close button works' ($close.pass -and $close.closedFromFill)
    $marker=Join-Path $install '程式檔案\Data\preserve-user-data.txt'
    'Floatube installer test: preserve user data'|Set-Content -LiteralPath $marker -Encoding UTF8
    Start-Sleep -Seconds 2
    RunPackage $uninstall @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',('/LOG='+(Join-Path $reports 'installer-uninstall-v0.3.4.log')))
    $deadline=(Get-Date).AddSeconds(45)
    while((Test-Path -LiteralPath $appKey) -and (Get-Date) -lt $deadline){Start-Sleep -Milliseconds 250}
    $cleaned=$true
    Check 'uninstall entry removed' (-not(Test-Path -LiteralPath $appKey))
    Check 'launcher and bundled runtimes removed' (-not(Test-Path -LiteralPath (Join-Path $install 'Floatube.exe')) -and -not(Test-Path -LiteralPath (Join-Path $install '程式檔案\coreclr.dll')))
    Check 'personal settings and cache preserved' (Test-Path -LiteralPath $marker)
    $after=if(Test-Path -LiteralPath $nativeKey){(Get-Item -LiteralPath $nativeKey).GetValue('')}else{''}
    Check 'previous Chrome connection restored even after reinstall' ($after -eq $nativeBefore)
    Check 'start menu shortcuts removed' (-not(Test-Path -LiteralPath (Join-Path $group 'Floatube.lnk')))
    Check 'existing desktop shortcut unchanged after uninstall' ((Get-FileHash -LiteralPath $desktopLink).Hash -eq $desktopBefore)
    [ordered]@{status='verified';installer=$setup;payloadFilesChecked=$count;checks=$results;playerChecksPassed=$tests.Count;dataPreserved=$true;nativeConnectionRestored=$true}|ConvertTo-Json -Depth 5|
        Set-Content -LiteralPath (Join-Path $reports 'installer-validation-v0.3.4.json') -Encoding UTF8
    [pscustomobject]@{ChecksPassed=$results.Count;PayloadFilesChecked=$count;PlayerChecksPassed=$tests.Count;InstallReinstallUninstallPassed=$true}|ConvertTo-Json
}finally{
    if(-not $cleaned -and (Test-Path -LiteralPath $uninstall)){
        RunPackage $uninstall @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',('/LOG='+(Join-Path $reports 'installer-cleanup-v0.3.4.log')))
    }
}
