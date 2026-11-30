# ResSwitch 编译脚本（PowerShell 7 / Windows）
# 用法：在源码目录执行 .\build.ps1

$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "找不到 csc.exe：$csc" }

& $csc /nologo /target:winexe /platform:x64 /optimize /codepage:65001 `
    /win32icon:"$PSScriptRoot\ResSwitch.ico" `
    /win32manifest:"$PSScriptRoot\app.manifest" `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    /out:"$PSScriptRoot\ResSwitch.exe" `
    "$PSScriptRoot\ResSwitch.cs" "$PSScriptRoot\NvDisplay.cs" "$PSScriptRoot\AssemblyInfo.cs"

if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }

$len = (Get-Item "$PSScriptRoot\ResSwitch.exe").Length
Write-Host ("编译完成：ResSwitch.exe  {0:N0} KB" -f ($len / 1KB))
Write-Host "发布时把 ResSwitch.exe 与 ResSwitch.ico 放同一目录即可（图标文件用于托盘/窗口取高清图标，缺失会自动用 exe 内嵌图标）。"
