# 卸载 P&ID Navigator（只删自己装的那一个 bundle 目录）
param()
$ErrorActionPreference = 'Stop'
$pluginParent = [IO.Path]::GetFullPath((Join-Path $env:APPDATA 'Autodesk\ApplicationPlugins'))
$target = [IO.Path]::GetFullPath((Join-Path $pluginParent 'PidNavigator.bundle'))
if ((Split-Path -Parent $target) -ne $pluginParent) { throw "卸载路径校验失败：$target" }

if (Test-Path -LiteralPath $target) {
    Remove-Item -LiteralPath $target -Recurse -Force
    Write-Output "REMOVED=$target"
} else {
    Write-Output "NOT_INSTALLED=$target"
}
Write-Output "重启 AutoCAD 后生效。"
