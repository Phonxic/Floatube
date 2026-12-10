$ErrorActionPreference = 'Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
$project = Join-Path $PSScriptRoot 'src\Floatube\Floatube.csproj'
$cache = Join-Path $PSScriptRoot 'packages\cache'
$app = Join-Path $PSScriptRoot 'app'
if (Get-Process -Name Floatube -ErrorAction SilentlyContinue) { throw '請先關閉 Floatube，再執行一般版本編譯。' }
dotnet restore $project --source 'https://api.nuget.org/v3/index.json' --packages $cache
if ($LASTEXITCODE -ne 0) { throw '套件還原失敗。' }
dotnet publish $project -c Release --no-restore -o $app
if ($LASTEXITCODE -ne 0) { throw '編譯失敗。' }
Write-Host "已編譯：$app\Floatube.exe"
