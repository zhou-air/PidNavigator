# 安装 P&ID Navigator 到 AutoCAD（当前用户）
#   powershell -ExecutionPolicy Bypass -File scripts\install-autocad.ps1
#
# 安装位置：%APPDATA%\Autodesk\ApplicationPlugins\PidNavigator.bundle
# 装完启动 AutoCAD，命令行输入 PIDNAV 打开面板；卸载见 uninstall-autocad.ps1。
param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release'
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot

# AutoCAD 只在启动那一刻扫描 ApplicationPlugins 目录。安装之前就已经开着的 AutoCAD 实例
# 读不到这个 bundle，命令行输入 PIDNAV 会提示"未知命令"。所以先在安装开始处记录运行状态，
# 装完再据此给出"必须重启 AutoCAD"的明确提示，而不是让用户自己猜。
$acadRunningBeforeInstall = @(Get-Process -Name 'acad' -ErrorAction SilentlyContinue)

$sourceRoot = Join-Path $projectRoot "src\PidNavigator.AutoCAD\bin\$Configuration\net48"
foreach ($dll in 'PidNavigator.dll', 'PidNavigator.Cad.dll', 'PidNavigator.Core.dll') {
    $path = Join-Path $sourceRoot $dll
    if (-not (Test-Path -LiteralPath $path)) {
        throw "缺少 $dll，请先运行 scripts\build.ps1（当前配置：$Configuration）"
    }
}

$pluginParent = [IO.Path]::GetFullPath((Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins'))
$target = [IO.Path]::GetFullPath((Join-Path $pluginParent 'PidNavigator.bundle'))
if ((Split-Path -Parent $target) -ne $pluginParent) { throw "安装路径校验失败：$target" }

if (Test-Path -LiteralPath $target) { Remove-Item -LiteralPath $target -Recurse -Force }
$contents = Join-Path $target 'Contents\Windows'
New-Item -ItemType Directory -Path $contents -Force | Out-Null

Copy-Item -LiteralPath (Join-Path $projectRoot 'autocad-bundle\PidNavigator.bundle\PackageContents.xml') -Destination (Join-Path $target 'PackageContents.xml')
foreach ($dll in 'PidNavigator.dll', 'PidNavigator.Cad.dll', 'PidNavigator.Core.dll') {
    Copy-Item -LiteralPath (Join-Path $sourceRoot $dll) -Destination (Join-Path $contents $dll)
}
Copy-Item -LiteralPath (Join-Path $sourceRoot 'config') -Destination (Join-Path $contents 'config') -Recurse

Write-Output "INSTALLED=$target"

if ($acadRunningBeforeInstall.Count -gt 0) {
    $running = ($acadRunningBeforeInstall | ForEach-Object {
        "PID $($_.Id)（启动于 $($_.StartTime.ToString('HH:mm:ss'))）"
    }) -join '、'

    Write-Host ""
    Write-Host "!!  检测到 AutoCAD 正在运行：${running}" -ForegroundColor Yellow
    Write-Host "!!  已经在跑的这个实例可能读不到刚装进去的 PidNavigator。" -ForegroundColor Yellow
    Write-Host "!!  若敲 PIDNAV 提示未知命令，按这个顺序查：" -ForegroundColor Yellow
    Write-Host "!!    1) 系统变量 APPAUTOLOAD 是否为 14 —— 0 表示任何插件都不加载（本机踩过的真坑）" -ForegroundColor Yellow
    Write-Host "!!    2) 完全退出 AutoCAD 再重新打开" -ForegroundColor Yellow
    Write-Host "!!    3) 命令行敲 APPAUTOLOADER 命令，用 Reload 立即重新加载，不用重启" -ForegroundColor Yellow
    Write-Host "!!  想立刻验证 DLL 本身没问题，可以在当前实例里 NETLOAD：$sourceRoot\PidNavigator.dll" -ForegroundColor Yellow
    Write-Host ""
}
else {
    Write-Output "启动 AutoCAD 后在命令行输入 PIDNAV 打开面板。"
    Write-Output "若提示未知命令，检查系统变量 APPAUTOLOAD 是否为 14（0 = 任何插件都不加载）。"
}
