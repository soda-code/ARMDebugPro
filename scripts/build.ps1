# ARMDebugPro 单文件自包含发布脚本（net10.0-windows / win-x64）
$ErrorActionPreference = "Stop"

# 若旧进程正在运行则先停止，避免 MSB3027 文件占用
Get-Process -Name "ARMDebugPro" -ErrorAction SilentlyContinue | Stop-Process -Force

# 清理编译残留（Debug/Release 的 bin/obj），避免旧中间产物混入发布
foreach ($cfg in @("Debug", "Release")) {
  dotnet clean core/ArmDebugPro.Core.csproj -c $cfg --nologo -v q 2>&1 | Out-Null
  dotnet clean desktop/ArmDebugPro.Desktop.csproj -c $cfg --nologo -v q 2>&1 | Out-Null
}
Write-Host "[ARMDebugPro] 已清理 Debug/Release 编译残留" -ForegroundColor DarkGray

# 清理旧产物：保证 dist 里只有本次发布结果，不残留任何历史文件
if (Test-Path ./dist) { Remove-Item ./dist -Recurse -Force }

Write-Host "[ARMDebugPro] 开始发布单文件可执行程序 (net10.0-windows / win-x64)..." -ForegroundColor Cyan
dotnet publish desktop/ArmDebugPro.Desktop.csproj -c Release -o ./dist --nologo

$exe = Get-Item ./dist/ARMDebugPro.exe
$productVersion = $exe.VersionInfo.ProductVersion
Write-Host ("[ARMDebugPro] 构建完成：dist/ARMDebugPro.exe（{0:N2} MB，单文件自包含，版本 {1}）" -f ($exe.Length / 1MB), $productVersion) -ForegroundColor Green