# 无头冒烟测试：accoreconsole 打开 DWG 副本 → NETLOAD 扫描程序集 → 输出 JSON 统计 → 校验源文件未被改动
#   powershell -ExecutionPolicy Bypass -File scripts\run-scan-smoke.ps1 -InputDwg "D:\some\pid.dwg"
#
# 注意：必须加载 PidNavigator.Cad.dll（无 WPF）。主插件 PidNavigator.dll 引用 WPF，
# accoreconsole 加载它会直接崩进程——这是 AutoCAD 无头环境的限制，不是插件缺陷。
param(
    [string]$InputDwg,
    [string]$OutputDirectory
)
$ErrorActionPreference = 'Stop'
$projectRoot = Split-Path -Parent $PSScriptRoot
if ([string]::IsNullOrWhiteSpace($InputDwg)) { $InputDwg = Join-Path $projectRoot 'artifacts\smoke\sample.dwg' }
if ([string]::IsNullOrWhiteSpace($OutputDirectory)) { $OutputDirectory = Join-Path $projectRoot 'artifacts\smoke' }
$InputDwg = [IO.Path]::GetFullPath($InputDwg)
$OutputDirectory = [IO.Path]::GetFullPath($OutputDirectory)
if (-not (Test-Path -LiteralPath $InputDwg)) { throw "DWG not found: $InputDwg" }
New-Item -ItemType Directory -Path $OutputDirectory -Force | Out-Null

$pluginDll = Join-Path $projectRoot 'src\PidNavigator.Cad\bin\Release\net48\PidNavigator.Cad.dll'
if (-not (Test-Path -LiteralPath $pluginDll)) { throw "Build Release first: $pluginDll" }

$tempRoot = [IO.Path]::GetFullPath((Join-Path $env:TEMP 'PidNavigator'))
$runDirectory = [IO.Path]::GetFullPath((Join-Path $tempRoot ('cad-' + [Guid]::NewGuid().ToString('N'))))
if (-not $runDirectory.StartsWith($tempRoot + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) { throw 'Temporary directory validation failed.' }
New-Item -ItemType Directory -Path $runDirectory -Force | Out-Null

try {
    $stagedDwg = Join-Path $runDirectory (Split-Path -Leaf $InputDwg)
    Copy-Item -LiteralPath $InputDwg -Destination $stagedDwg
    $scriptPath = Join-Path $runDirectory 'scan.scr'
    $trustedPluginDirectory = (Split-Path -Parent $pluginDll).Replace('\', '/')

    @(
        '(setq pidnavOldTrusted (getvar "TRUSTEDPATHS"))',
        '(setq pidnavOldFileDia (getvar "FILEDIA"))',
        "(setvar `"TRUSTEDPATHS`" (strcat pidnavOldTrusted `";$trustedPluginDirectory`"))",
        '(setvar "FILEDIA" 0)',
        'NETLOAD',
        $pluginDll,
        'PIDNAV_SCAN_TO_JSON',
        '(setvar "FILEDIA" pidnavOldFileDia)',
        '(setvar "TRUSTEDPATHS" pidnavOldTrusted)',
        'QUIT'
    ) | Set-Content -LiteralPath $scriptPath -Encoding ASCII

    $leaf = [IO.Path]::GetFileNameWithoutExtension($InputDwg)
    $jsonOutput = Join-Path $OutputDirectory ($leaf + '.scan.json')
    $consoleLog = Join-Path $OutputDirectory ($leaf + '.console.log')

    $before = (Get-FileHash -Algorithm SHA256 -LiteralPath $InputDwg).Hash
    $env:PIDNAV_OUTPUT = $jsonOutput
    $coreConsole = 'D:\AutoCAD 2021\accoreconsole.exe'
    & $coreConsole /i $stagedDwg /s $scriptPath /l en-US /product ACAD 2>&1 | Tee-Object -FilePath $consoleLog
    $exitCode = $LASTEXITCODE
    $after = (Get-FileHash -Algorithm SHA256 -LiteralPath $InputDwg).Hash

    if ($before -ne $after) { throw 'Source DWG hash changed.' }
    if ($exitCode -ne 0) { throw "AutoCAD Core Console failed. Exit code: $exitCode" }
    if (-not (Test-Path -LiteralPath $jsonOutput)) { throw "Scan JSON was not generated: $jsonOutput" }

    $report = Get-Content -LiteralPath $jsonOutput -Raw -Encoding UTF8 | ConvertFrom-Json
    Write-Output ("SMOKE_OK HASH_UNCHANGED=True TEXT={0} TAGS={1} OCC={2} NEARMISS={3} MS={4}" -f `
        $report.ScannedTextCount, $report.TagCount, $report.OccurrenceCount, $report.NearMissCount, $report.DurationMilliseconds)
    Write-Output "  json=$jsonOutput"
    Write-Output "  log =$consoleLog"
} finally {
    Remove-Item Env:\PIDNAV_OUTPUT -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $runDirectory) { Remove-Item -LiteralPath $runDirectory -Recurse -Force }
}
