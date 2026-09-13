# 构建 P&ID Navigator
#   powershell -ExecutionPolicy Bypass -File scripts\build.ps1
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',
    [string]$AutoCadInstallDir = 'D:\AutoCAD 2021'
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot

dotnet build (Join-Path $projectRoot 'PidNavigator.sln') -c $Configuration -p:AutoCadInstallDir="$AutoCadInstallDir"
if ($LASTEXITCODE -ne 0) { throw "Build failed. Exit code: $LASTEXITCODE" }

$output = Join-Path $projectRoot "src\PidNavigator.AutoCAD\bin\$Configuration\net48"
Write-Output "BUILD_OK CONFIG=$Configuration OUTPUT=$output"
Write-Output "  产物："
Write-Output "    PidNavigator.dll       (面板 UI + PIDNAV)"
Write-Output "    PidNavigator.Cad.dll   (扫描/定位，无 WPF)"
Write-Output "    PidNavigator.Core.dll  (识别与索引)"
Write-Output "  config\pid_extraction.json / tag_rules.json"
Write-Output ""
Write-Output "下一步：scripts\install-autocad.ps1 安装到 AutoCAD（或双击 install.cmd）"
