param([string]$Output)
$ErrorActionPreference='Stop'
$dev=Split-Path -Parent $PSScriptRoot
if(-not $Output){$Output=Join-Path (Split-Path -Parent $dev) 'app'}
$project=Join-Path $dev 'src\Floatube\Floatube.csproj'
dotnet publish $project -c Release -r win-x64 --self-contained false -p:DebugType=None --source 'https://api.nuget.org/v3/index.json' --packages (Join-Path $dev 'cache\packages') -o $Output
if($LASTEXITCODE -ne 0){throw '編譯失敗。'}
