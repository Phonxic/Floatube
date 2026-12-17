param([Parameter(Mandatory=$true)][string]$Output)
$ErrorActionPreference='Stop'
$dev=Split-Path -Parent $PSScriptRoot
$source=Join-Path $dev 'src\Launcher'
$vswhere=Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$installation=& $vswhere -latest -prerelease -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if(-not $installation){throw '需要 Visual C++ 建置工具與 Windows SDK。'}
$intermediate=Join-Path $dev 'builds\launcher';New-Item -ItemType Directory -Force -Path $intermediate|Out-Null
$commands=@('@echo off',('call "'+(Join-Path $installation 'VC\Auxiliary\Build\vcvars64.bat')+'" >nul'),'if errorlevel 1 exit /b 1',('cd /d "'+$source+'"'),('rc /nologo /fo "'+$intermediate+'\launcher.res" launcher.rc'),'if errorlevel 1 exit /b 1',('cl /nologo /O2 /MT /utf-8 launcher.c /Fo"'+$intermediate+'\launcher.obj" /Fe"'+$Output+'" /link /SUBSYSTEM:WINDOWS "'+$intermediate+'\launcher.res" user32.lib'),'exit /b %errorlevel%')
$batch=Join-Path $intermediate 'build.cmd';$commands|Set-Content -LiteralPath $batch -Encoding ASCII
& $env:ComSpec /d /c $batch
if($LASTEXITCODE -ne 0){throw '啟動器編譯失敗。'}
